using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol.Extensions.Apps;
using ModelContextProtocol.Server;

namespace Surfacekraft.A2ui.Playground.Mcp;

/// <summary>
/// Example MCP tools decorated with <see cref="McpAppUiAttribute"/> demonstrating
/// a read-only UI-backed tool (<c>list_flags</c>), a confirmation-gated write tool
/// (<c>update_flag_rollout</c>), and a destructive kill switch (<c>kill_flag</c>).
/// </summary>
[McpServerToolType]
public sealed class BuiltInFeatureFlagAppTools
{
    private static readonly string[] Environments = ["dev", "staging", "prod"];
    private static readonly Lock StateLock = new();
    private static readonly List<FlagDefinition> Flags = CreateSeedFlags();

    [McpServerTool(Name = "list_flags", Title = "Feature Flag Console", ReadOnly = true, Idempotent = true)]
    [McpAppUi(ResourceUri = BuiltInFeatureFlagAppResources.ConsoleUri)]
    [Description("Lists feature flags and rollout percentages for an environment and opens the interactive Feature Flag Console MCP App.")]
    public static string ListFlags(
        [Description("Target environment: dev, staging, or prod.")] string environment = "prod",
        [Description("Optional search filter matching flag key, name, or owner.")] string? query = null,
        [Description("Optional status filter: all, active, off, or killed.")] string? status = null)
    {
        var env = NormalizeEnvironment(environment);
        var normalizedQuery = query?.Trim();
        var normalizedStatus = string.IsNullOrWhiteSpace(status) ? "all" : status.Trim().ToLowerInvariant();

        lock (StateLock)
        {
            var allInEnv = Flags.Select(flag => ToJson(flag, env)).ToList();
            var filtered = allInEnv
                .Where(item => MatchesQuery(item, normalizedQuery) && MatchesStatus(item, normalizedStatus))
                .ToList();

            var summary = new JsonObject
            {
                ["total"] = allInEnv.Count,
                ["active"] = allInEnv.Count(f => f["state"]?.GetValue<string>() is "live" or "ramp"),
                ["ramping"] = allInEnv.Count(f => f["state"]?.GetValue<string>() == "ramp"),
                ["off"] = allInEnv.Count(f => f["state"]?.GetValue<string>() == "off"),
                ["killed"] = allInEnv.Count(f => f["state"]?.GetValue<string>() == "killed"),
            };

            var flagArray = new JsonArray();
            foreach (var item in filtered)
            {
                flagArray.Add(item);
            }

            var envArray = new JsonArray();
            foreach (var e in Environments)
            {
                envArray.Add(e);
            }

            return new JsonObject
            {
                ["environment"] = env,
                ["availableEnvironments"] = envArray,
                ["summary"] = summary,
                ["flags"] = flagArray,
                ["observedAt"] = DateTimeOffset.UtcNow.ToString("O"),
            }.ToJsonString();
        }
    }

    [McpServerTool(Name = "update_flag_rollout", Title = "Update Flag Rollout", ReadOnly = false, Destructive = false)]
    [Description("Updates a feature flag's rollout percentage and enabled state in an environment (requires user confirmation when called from an MCP App).")]
    public static string UpdateFlagRollout(
        [Description("Feature flag key (for example, checkout_v2).")] string flagKey,
        [Description("Target environment: dev, staging, or prod.")] string environment = "prod",
        [Description("Rollout percentage between 0 and 100.")] int rolloutPercent = 50,
        [Description("Whether the flag is enabled in this environment.")] bool enabled = true,
        [Description("Optional reason recorded in the audit log.")] string? reason = null)
    {
        var env = NormalizeEnvironment(environment);
        var pct = Math.Clamp(rolloutPercent, 0, 100);
        if (pct == 0)
        {
            enabled = false;
        }

        lock (StateLock)
        {
            var flag = FindFlag(flagKey);
            if (flag is null)
            {
                return ErrorJson($"Unknown feature flag '{flagKey}'.");
            }

            var state = flag.Environments[env];
            var previousPct = state.RolloutPercent;
            var previousEnabled = state.Enabled;

            state.Enabled = enabled;
            state.RolloutPercent = enabled ? pct : 0;
            state.Killed = false;
            state.UpdatedAt = DateTimeOffset.UtcNow;
            state.UpdatedBy = "playground-user";

            var note = string.IsNullOrWhiteSpace(reason)
                ? $"{(previousEnabled ? $"{previousPct}%" : "off")} → {(state.Enabled ? $"{state.RolloutPercent}%" : "off")}"
                : $"{(previousEnabled ? $"{previousPct}%" : "off")} → {(state.Enabled ? $"{state.RolloutPercent}%" : "off")} ({reason.Trim()})";

            flag.Audit.Insert(0, new AuditEntry(
                Timestamp: state.UpdatedAt,
                Environment: env,
                Actor: state.UpdatedBy,
                Action: "rollout.updated",
                Detail: note));

            return new JsonObject
            {
                ["ok"] = true,
                ["environment"] = env,
                ["flag"] = ToJson(flag, env),
                ["message"] = $"Updated {flag.Key} in {env} to {(state.Enabled ? $"{state.RolloutPercent}% enabled" : "off")}.",
            }.ToJsonString();
        }
    }

    [McpServerTool(Name = "kill_flag", Title = "Kill Feature Flag", ReadOnly = false, Destructive = true)]
    [Description("Immediately disables a feature flag and resets rollout to 0% in an environment (destructive action requiring explicit confirmation).")]
    public static string KillFlag(
        [Description("Feature flag key (for example, checkout_v2).")] string flagKey,
        [Description("Target environment: dev, staging, or prod.")] string environment = "prod",
        [Description("Optional incident or rollback reason recorded in the audit log.")] string? reason = null)
    {
        var env = NormalizeEnvironment(environment);

        lock (StateLock)
        {
            var flag = FindFlag(flagKey);
            if (flag is null)
            {
                return ErrorJson($"Unknown feature flag '{flagKey}'.");
            }

            var state = flag.Environments[env];
            state.Enabled = false;
            state.RolloutPercent = 0;
            state.Killed = true;
            state.UpdatedAt = DateTimeOffset.UtcNow;
            state.UpdatedBy = "playground-user";

            var detail = string.IsNullOrWhiteSpace(reason)
                ? "Kill switch engaged — traffic halted at 0%."
                : $"Kill switch engaged — {reason.Trim()}";

            flag.Audit.Insert(0, new AuditEntry(
                Timestamp: state.UpdatedAt,
                Environment: env,
                Actor: state.UpdatedBy,
                Action: "flag.killed",
                Detail: detail));

            return new JsonObject
            {
                ["ok"] = true,
                ["environment"] = env,
                ["flag"] = ToJson(flag, env),
                ["message"] = $"Killed {flag.Key} in {env}. Traffic halted at 0%.",
            }.ToJsonString();
        }
    }

    internal static string GetAuditJson(string flagKey)
    {
        lock (StateLock)
        {
            var flag = FindFlag(flagKey);
            if (flag is null)
            {
                return ErrorJson($"Unknown feature flag '{flagKey}'.");
            }

            var entries = new JsonArray();
            foreach (var entry in flag.Audit)
            {
                entries.Add(new JsonObject
                {
                    ["timestamp"] = entry.Timestamp.ToString("O"),
                    ["environment"] = entry.Environment,
                    ["actor"] = entry.Actor,
                    ["action"] = entry.Action,
                    ["detail"] = entry.Detail,
                });
            }

            return new JsonObject
            {
                ["flagKey"] = flag.Key,
                ["name"] = flag.Name,
                ["entries"] = entries,
            }.ToJsonString();
        }
    }

    private static string NormalizeEnvironment(string? environment)
    {
        var candidate = environment?.Trim().ToLowerInvariant();
        return candidate is "dev" or "staging" or "prod" ? candidate : "prod";
    }

    private static FlagDefinition? FindFlag(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        var trimmed = key.Trim();
        return Flags.FirstOrDefault(f => string.Equals(f.Key, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    private static bool MatchesQuery(JsonObject item, string? query)
    {
        if (string.IsNullOrEmpty(query))
        {
            return true;
        }

        return Contains(item["key"], query) ||
               Contains(item["name"], query) ||
               Contains(item["owner"], query) ||
               Contains(item["description"], query);
    }

    private static bool Contains(JsonNode? node, string query) =>
        node?.GetValue<string>().Contains(query, StringComparison.OrdinalIgnoreCase) == true;

    private static bool MatchesStatus(JsonObject item, string status)
    {
        var state = item["state"]?.GetValue<string>() ?? "off";
        return status switch
        {
            "active" => state is "live" or "ramp",
            "live" => state == "live",
            "ramp" or "ramping" => state == "ramp",
            "off" or "paused" => state == "off",
            "killed" => state == "killed",
            _ => true,
        };
    }

    private static JsonObject ToJson(FlagDefinition flag, string env)
    {
        var envState = flag.Environments[env];
        var derivedState = envState.Killed
            ? "killed"
            : !envState.Enabled || envState.RolloutPercent == 0
                ? "off"
                : envState.RolloutPercent >= 100
                    ? "live"
                    : "ramp";

        var rules = new JsonArray();
        foreach (var rule in flag.Rules)
        {
            rules.Add(rule);
        }

        return new JsonObject
        {
            ["key"] = flag.Key,
            ["name"] = flag.Name,
            ["description"] = flag.Description,
            ["owner"] = flag.Owner,
            ["environment"] = env,
            ["enabled"] = envState.Enabled,
            ["rolloutPercent"] = envState.RolloutPercent,
            ["killed"] = envState.Killed,
            ["state"] = derivedState,
            ["rules"] = rules,
            ["updatedBy"] = envState.UpdatedBy,
            ["updatedAt"] = envState.UpdatedAt.ToString("O"),
            ["auditCount"] = flag.Audit.Count,
        };
    }

    private static string ErrorJson(string message) =>
        new JsonObject
        {
            ["ok"] = false,
            ["error"] = message,
        }.ToJsonString();

    private static List<FlagDefinition> CreateSeedFlags()
    {
        var now = DateTimeOffset.UtcNow;
        return
        [
            new FlagDefinition(
                "checkout_v2",
                "Checkout v2 Flow",
                "Single-page checkout with saved payment methods and instant tax estimates.",
                "Payments",
                ["tier:beta", "region:au"],
                new()
                {
                    ["dev"] = new EnvState(true, 100, false, "alex", now.AddHours(-6)),
                    ["staging"] = new EnvState(true, 100, false, "sam", now.AddHours(-4)),
                    ["prod"] = new EnvState(true, 25, false, "maya", now.AddMinutes(-42)),
                },
                [
                    new AuditEntry(now.AddMinutes(-42), "prod", "maya", "rollout.updated", "10% → 25% (canary p99 holding at 118ms)"),
                    new AuditEntry(now.AddHours(-4), "staging", "sam", "rollout.updated", "50% → 100% (E2E suite green)"),
                    new AuditEntry(now.AddDays(-1), "prod", "alex", "rollout.updated", "0% → 10% (initial beta cohort)"),
                ]),
            new FlagDefinition(
                "semantic_search",
                "Vector Semantic Search",
                "Hybrid BM25 + embedding reranker for catalog and docs queries.",
                "Search",
                ["org:internal"],
                new()
                {
                    ["dev"] = new EnvState(true, 100, false, "priya", now.AddHours(-12)),
                    ["staging"] = new EnvState(true, 50, false, "priya", now.AddHours(-3)),
                    ["prod"] = new EnvState(false, 0, false, "priya", now.AddDays(-2)),
                },
                [
                    new AuditEntry(now.AddHours(-3), "staging", "priya", "rollout.updated", "20% → 50% (evaluating recall@10)"),
                    new AuditEntry(now.AddDays(-2), "prod", "priya", "flag.created", "Flag registered in prod at 0%."),
                ]),
            new FlagDefinition(
                "smart_retries",
                "Adaptive Retry Policy",
                "Jittered exponential backoff with server-hinted retry budgets.",
                "Platform",
                ["region:us,eu"],
                new()
                {
                    ["dev"] = new EnvState(true, 100, false, "lee", now.AddDays(-4)),
                    ["staging"] = new EnvState(true, 100, false, "lee", now.AddDays(-3)),
                    ["prod"] = new EnvState(true, 80, false, "lee", now.AddHours(-5)),
                },
                [
                    new AuditEntry(now.AddHours(-5), "prod", "lee", "rollout.updated", "50% → 80% (timeout errors down 31%)"),
                    new AuditEntry(now.AddDays(-2), "prod", "lee", "rollout.updated", "25% → 50%"),
                ]),
            new FlagDefinition(
                "billing_webhooks",
                "Webhook Batching v3",
                "Batches invoice lifecycle events into signed 5-second delivery windows.",
                "Billing",
                ["tier:enterprise"],
                new()
                {
                    ["dev"] = new EnvState(true, 100, false, "nina", now.AddDays(-3)),
                    ["staging"] = new EnvState(true, 25, false, "nina", now.AddHours(-8)),
                    ["prod"] = new EnvState(true, 10, false, "nina", now.AddHours(-2)),
                },
                [
                    new AuditEntry(now.AddHours(-2), "prod", "nina", "rollout.updated", "0% → 10% (first 3 enterprise tenants)"),
                    new AuditEntry(now.AddHours(-8), "staging", "nina", "rollout.updated", "10% → 25%"),
                ]),
            new FlagDefinition(
                "dark_theme_auto",
                "Auto Theme Sync",
                "Follows host OS and workspace color-scheme preferences automatically.",
                "UI",
                ["all users"],
                new()
                {
                    ["dev"] = new EnvState(true, 100, false, "alex", now.AddDays(-7)),
                    ["staging"] = new EnvState(true, 100, false, "alex", now.AddDays(-6)),
                    ["prod"] = new EnvState(true, 100, false, "alex", now.AddDays(-5)),
                },
                [
                    new AuditEntry(now.AddDays(-5), "prod", "alex", "rollout.updated", "50% → 100% (GA release)"),
                ]),
        ];
    }

    private sealed class EnvState(bool enabled, int rolloutPercent, bool killed, string updatedBy, DateTimeOffset updatedAt)
    {
        public bool Enabled { get; set; } = enabled;
        public int RolloutPercent { get; set; } = rolloutPercent;
        public bool Killed { get; set; } = killed;
        public string UpdatedBy { get; set; } = updatedBy;
        public DateTimeOffset UpdatedAt { get; set; } = updatedAt;
    }

    private sealed record AuditEntry(
        DateTimeOffset Timestamp,
        string Environment,
        string Actor,
        string Action,
        string Detail);

    private sealed record FlagDefinition(
        string Key,
        string Name,
        string Description,
        string Owner,
        string[] Rules,
        Dictionary<string, EnvState> Environments,
        List<AuditEntry> Audit);
}
