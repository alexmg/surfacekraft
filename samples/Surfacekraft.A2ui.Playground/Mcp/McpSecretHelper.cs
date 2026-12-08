using System.Text;
using System.Text.RegularExpressions;

namespace Surfacekraft.A2ui.Playground.Mcp;

/// <summary>
/// Secret masking, sensitive-key detection, <c>${ENV_VAR}</c> expansion, and slug normalization
/// shared by MCP server persistence and connection setup.
/// </summary>
public static partial class McpSecretHelper
{
    public const string MaskValue = "••••";

    private static readonly string[] SensitiveSubstrings =
    [
        "authorization",
        "token",
        "secret",
        "password",
        "passwd",
        "apikey",
        "api_key",
        "api-key",
        "access_key",
        "access-key",
        "private_key",
        "private-key",
        "client_key",
        "client-key",
        "auth_key",
        "auth-key",
        "credential",
        "cookie",
        "bearer",
        "jwt",
    ];

    public static bool IsSensitiveKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        var normalized = key.Trim().ToLowerInvariant();
        if (normalized is "key" or "pwd" or "pat" or "auth" or "x-api-key")
        {
            return true;
        }

        if (normalized.EndsWith("_key", StringComparison.Ordinal) ||
            normalized.EndsWith("-key", StringComparison.Ordinal) ||
            normalized.EndsWith("_pwd", StringComparison.Ordinal) ||
            normalized.EndsWith("-pwd", StringComparison.Ordinal) ||
            normalized.EndsWith("_pat", StringComparison.Ordinal) ||
            normalized.EndsWith("-pat", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var marker in SensitiveSubstrings)
        {
            if (normalized.Contains(marker, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsMasked(string key, IReadOnlySet<string>? explicitSecretKeys) =>
        IsSensitiveKey(key) || (explicitSecretKeys is not null && explicitSecretKeys.Contains(key));

    public static IReadOnlyList<McpMaskedEntry> ToMaskedEntries(
        IReadOnlyDictionary<string, string> values,
        IReadOnlySet<string>? explicitSecretKeys)
    {
        var result = new List<McpMaskedEntry>(values.Count);
        foreach (var (key, value) in values.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
        {
            var isSecret = IsMasked(key, explicitSecretKeys);
            var hasValue = !string.IsNullOrEmpty(value);
            result.Add(new McpMaskedEntry(
                Key: key,
                Value: isSecret && hasValue ? MaskValue : value,
                IsSecret: isSecret,
                HasValue: hasValue));
        }

        return result;
    }

    public static (Dictionary<string, string> Values, HashSet<string> SecretKeys) MergeKeyValues(
        IEnumerable<McpKeyValueInput>? inputs,
        IReadOnlyDictionary<string, string>? existingValues,
        IReadOnlySet<string>? existingSecretKeys,
        StringComparer keyComparer)
    {
        var merged = new Dictionary<string, string>(keyComparer);
        var secrets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (inputs is null)
        {
            if (existingValues is not null)
            {
                foreach (var (k, v) in existingValues)
                {
                    merged[k] = v;
                }
            }

            if (existingSecretKeys is not null)
            {
                foreach (var k in existingSecretKeys)
                {
                    if (merged.ContainsKey(k))
                    {
                        secrets.Add(k);
                    }
                }
            }

            return (merged, secrets);
        }

        foreach (var item in inputs)
        {
            var key = item.Key?.Trim();
            if (string.IsNullOrWhiteSpace(key))
            {
                continue;
            }

            string? priorValue = null;
            var hasExisting = existingValues is not null && existingValues.TryGetValue(key, out priorValue);
            var keepExisting = item.KeepExisting || (hasExisting && string.Equals(item.Value, MaskValue, StringComparison.Ordinal));
            var resolvedValue = keepExisting
                ? (priorValue ?? string.Empty)
                : (item.Value ?? string.Empty);

            merged[key] = resolvedValue;

            var explicitlySecret = item.IsSecret
                ?? (existingSecretKeys is not null && existingSecretKeys.Contains(key));
            if (explicitlySecret || IsSensitiveKey(key))
            {
                secrets.Add(key);
            }
        }

        return (merged, secrets);
    }

    public static string ExpandEnvironmentVariables(
        string value,
        ICollection<string>? unresolvedVars = null,
        Func<string, string?>? envLookup = null)
    {
        if (string.IsNullOrEmpty(value) || !value.Contains("${", StringComparison.Ordinal))
        {
            return value;
        }

        var lookup = envLookup ?? Environment.GetEnvironmentVariable;
        return EnvVarRegex().Replace(value, match =>
        {
            var varName = match.Groups[1].Value;
            var resolved = lookup(varName);
            if (resolved is null)
            {
                unresolvedVars?.Add(varName);
                return match.Value;
            }

            return resolved;
        });
    }

    public static string SlugifyId(string? raw, string fallback = "mcp-server")
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        var sb = new StringBuilder(raw.Length);
        var prevDash = false;
        foreach (var ch in raw.Trim().ToLowerInvariant())
        {
            if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '_')
            {
                sb.Append(ch);
                prevDash = false;
            }
            else if (ch is '-' or ' ' or '.' or '/' or ':')
            {
                if (sb.Length > 0 && !prevDash)
                {
                    sb.Append('-');
                    prevDash = true;
                }
            }
        }

        var result = sb.ToString().Trim('-');
        return string.IsNullOrEmpty(result) ? fallback : result;
    }

    [GeneratedRegex(@"\$\{([A-Za-z_][A-Za-z0-9_]*)\}")]
    private static partial Regex EnvVarRegex();
}
