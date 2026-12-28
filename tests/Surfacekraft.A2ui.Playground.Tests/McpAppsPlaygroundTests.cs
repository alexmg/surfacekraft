using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Surfacekraft.A2ui.Playground.Agent;
using Surfacekraft.A2ui.Playground.Configuration;
using Surfacekraft.A2ui.Playground.Mcp;
using Surfacekraft.McpApps;

namespace Surfacekraft.A2ui.Playground.Tests;

public sealed class McpAppsPlaygroundTests
{
    private sealed class FakeMcpAppClientHandle : IMcpClientHandle
    {
        private readonly McpAppResourceSnapshot _snapshot;

        public FakeMcpAppClientHandle(McpAppResourceSnapshot snapshot)
        {
            _snapshot = snapshot;
            var listFlagsFn = AIFunctionFactory.Create(
                (string environment) => $"{{\"environment\":\"{environment}\",\"flags\":[]}}",
                "list_flags");
            var updateRolloutFn = AIFunctionFactory.Create(
                (string flagKey, string environment, int rolloutPercent) => $"{{\"ok\":true,\"flagKey\":\"{flagKey}\",\"environment\":\"{environment}\",\"rolloutPercent\":{rolloutPercent}}}",
                "update_flag_rollout");
            var killFlagFn = AIFunctionFactory.Create(
                (string flagKey, string environment) => $"{{\"ok\":true,\"flagKey\":\"{flagKey}\",\"environment\":\"{environment}\",\"killed\":true}}",
                "kill_flag");
            var appOnlyFn = AIFunctionFactory.Create(
                (string flagKey) => $"{{\"ok\":true,\"flagKey\":\"{flagKey}\",\"internal\":true}}",
                "internal_refresh_flag");

            Tools =
            [
                new McpDiscoveredTool(
                    Function: listFlagsFn,
                    Name: "list_flags",
                    Title: "Feature Flag Console",
                    Description: "List feature flags",
                    ReadOnlyHint: true,
                    DestructiveHint: false,
                    IdempotentHint: true,
                    OpenWorldHint: false,
                    UiMetadata: new McpAppToolMetadata("ui://demo/feature-flags.html", [])),
                new McpDiscoveredTool(
                    Function: updateRolloutFn,
                    Name: "update_flag_rollout",
                    Title: "Update Flag Rollout",
                    Description: "Update flag rollout percent",
                    ReadOnlyHint: false,
                    DestructiveHint: false,
                    IdempotentHint: false,
                    OpenWorldHint: false),
                new McpDiscoveredTool(
                    Function: killFlagFn,
                    Name: "kill_flag",
                    Title: "Kill Feature Flag",
                    Description: "Disable flag immediately",
                    ReadOnlyHint: false,
                    DestructiveHint: true,
                    IdempotentHint: false,
                    OpenWorldHint: false),
                new McpDiscoveredTool(
                    Function: appOnlyFn,
                    Name: "internal_refresh_flag",
                    Title: "Internal Refresh",
                    Description: "App-only refresh helper",
                    ReadOnlyHint: true,
                    DestructiveHint: false,
                    IdempotentHint: true,
                    OpenWorldHint: false,
                    UiMetadata: new McpAppToolMetadata("ui://demo/feature-flags.html", ["app"])),
            ];
        }

        public IReadOnlyList<McpDiscoveredTool> Tools { get; }
        public IReadOnlyList<string> Warnings { get; } = [];
        public List<string> DirectCalls { get; } = [];

        public Task<McpAppResourceSnapshot?> ReadResourceAsync(
            string resourceUri,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<McpAppResourceSnapshot?>(
                string.Equals(resourceUri, _snapshot.ResourceUri, StringComparison.Ordinal) ? _snapshot : null);

        public Task<McpAppToolExecutionResult> CallToolAsync(
            string toolName,
            JsonObject? arguments,
            CancellationToken cancellationToken = default)
        {
            DirectCalls.Add(toolName);
            return Task.FromResult(new McpAppToolExecutionResult(
                new JsonObject
                {
                    ["content"] = new JsonArray
                    {
                        (JsonNode)new JsonObject { ["type"] = "text", ["text"] = $"ran:{toolName}" },
                    },
                },
                IsError: false));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class StubMcpClientFactory(FakeMcpAppClientHandle handle) : IMcpClientFactory
    {
        public Task<IMcpClientHandle> ConnectAsync(
            McpServerDefinition definition,
            TimeSpan connectTimeout,
            TimeSpan toolTimeout,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IMcpClientHandle>(handle);
    }

    private sealed class ToolInvokingPlaygroundChatClient : IChatClient
    {
        public List<IReadOnlyList<string>> SeenToolLists { get; } = [];

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, """{"mode":"text","visualization":"text","confidence":0.9}""")));

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var toolNames = options?.Tools?.OfType<AIFunction>().Select(t => t.Name).ToList() ?? [];
            SeenToolLists.Add(toolNames);

            var flagsTool = options?.Tools?.OfType<AIFunction>().FirstOrDefault(t => t.Name == "list_flags");
            if (flagsTool is not null)
            {
                await flagsTool.InvokeAsync(
                    new AIFunctionArguments(new Dictionary<string, object?> { ["environment"] = "prod" }),
                    cancellationToken);
                yield return new ChatResponseUpdate(ChatRole.Assistant, "Prod");
                yield return new ChatResponseUpdate(ChatRole.Assistant, " has ");
                yield return new ChatResponseUpdate(ChatRole.Assistant, "5 flags.");
                yield break;
            }

            yield return new ChatResponseUpdate(ChatRole.Assistant, "<a2ui>\nroot = Text(\"Flags loaded\")\n</a2ui>");
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    private sealed class McpAppsPlaygroundFactory(
        FakeMcpAppClientHandle handle,
        ToolInvokingPlaygroundChatClient chatClient,
        string tempConfigPath)
        : WebApplicationFactory<A2uiPlaygroundAgent>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IChatClient>();
                services.AddSingleton<IChatClient>(chatClient);
                services.RemoveAll<IMcpClientFactory>();
                services.AddSingleton<IMcpClientFactory>(new StubMcpClientFactory(handle));
                services.RemoveAll<PlaygroundOptions>();
                services.AddSingleton(new PlaygroundOptions
                {
                    CodeAnalyzer = new CodeAnalyzerOptions { Enabled = false },
                    McpAppsDemo = new McpAppsDemoOptions { Enabled = false },
                    Mcp = new McpOptions
                    {
                        ConfigPath = tempConfigPath,
                        Servers =
                        [
                            new SeededMcpServerOptions
                            {
                                Id = "flags-demo",
                                Name = "Feature Flags Demo",
                                Transport = "http",
                                Url = "http://localhost:5058/mcp",
                                Enabled = true,
                                CatalogScope = "all",
                            },
                        ],
                    },
                });
            });
        }
    }

    [Fact]
    public async Task PlaygroundHost_StreamsMcpAppActivities_AndMediatesHostToolCalls()
    {
        var tempConfig = Path.Combine(Path.GetTempPath(), $"mcp-apps-pg-{Guid.NewGuid():N}.json");
        try
        {
            var snapshot = new McpAppResourceSnapshot(
                "ui://demo/feature-flags.html",
                "<!doctype html><html><body>Feature Flag Console</body></html>",
                McpAppConstants.HtmlMimeType,
                McpAppResourceMetadata.Empty,
                McpAppCspBuilder.Build(McpAppResourceMetadata.Empty));
            var handle = new FakeMcpAppClientHandle(snapshot);
            var chatClient = new ToolInvokingPlaygroundChatClient();

            await using var factory = new McpAppsPlaygroundFactory(handle, chatClient, tempConfig);
            using var client = factory.CreateClient();

            // 1. /api/agui/info advertises mcpAppsEnabled: true
            var infoJson = JsonNode.Parse(await client.GetStringAsync("/api/agui/info"))!.AsObject();
            infoJson["mcpAppsEnabled"]!.GetValue<bool>().Should().BeTrue();

            // 2. Wait briefly for seeded MCP server background connection and verify uiResourceUri metadata
            JsonObject? serversJson = null;
            for (var i = 0; i < 20; i++)
            {
                serversJson = JsonNode.Parse(await client.GetStringAsync("/api/mcp/servers"))!.AsObject();
                var demo = serversJson["servers"]!.AsArray()
                    .OfType<JsonObject>()
                    .FirstOrDefault(s => s["id"]?.GetValue<string>() == "flags-demo");
                if (demo?["status"]?.GetValue<string>() == "ready")
                {
                    break;
                }

                await Task.Delay(50);
            }

            serversJson!.ToJsonString().Should().Contain("ui://demo/feature-flags.html");

            static List<JsonObject> ParseSse(string rawSse)
            {
                var parsed = new List<JsonObject>();
                foreach (var line in rawSse.Split('\n'))
                {
                    var trimmed = line.Trim();
                    if (!trimmed.StartsWith("data:", StringComparison.Ordinal)) continue;
                    var json = trimmed["data:".Length..].Trim();
                    if (json.Length == 0 || json == "[DONE]") continue;
                    if (JsonNode.Parse(json) is JsonObject obj) parsed.Add(obj);
                }

                return parsed;
            }

            // 3. Pure rail="a2ui" excludes ui:// MCP App tools (strict rail isolation) while keeping plain data MCP tools
            var a2uiRunBody = new JsonObject
            {
                ["threadId"] = "pg-a2ui-iso-1",
                ["runId"] = "pg-a2ui-iso-r1",
                ["messages"] = new JsonArray
                {
                    new JsonObject { ["id"] = "u0", ["role"] = "user", ["content"] = "Show weather card" },
                },
                ["forwardedProps"] = new JsonObject { ["rail"] = "a2ui" },
            };
            var a2uiResp = await client.PostAsync(
                "/api/agui/agent/default/run",
                new StringContent(a2uiRunBody.ToJsonString(), Encoding.UTF8, "application/json"));
            a2uiResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var a2uiEvents = ParseSse(await a2uiResp.Content.ReadAsStringAsync());

            chatClient.SeenToolLists.Last().Should().NotContain("list_flags");
            chatClient.SeenToolLists.Last().Should().Contain("update_flag_rollout");
            a2uiEvents.Any(e =>
                e["activityType"]?.GetValue<string>() == McpAppConstants.ActivityType).Should().BeFalse();

            // 4. rail="mcp-apps" isolates MCP Apps: emits surfacekraft.routing(mcp_apps) + mcp-app snapshot/delta with zero A2UI surface collision
            var runBody = new JsonObject
            {
                ["threadId"] = "pg-mcp-1",
                ["runId"] = "pg-mcp-r1",
                ["messages"] = new JsonArray
                {
                    new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Show prod feature flags" },
                },
                ["forwardedProps"] = new JsonObject { ["rail"] = "mcp-apps" },
            };
            var sseResp = await client.PostAsync(
                "/api/agui/agent/default/run",
                new StringContent(runBody.ToJsonString(), Encoding.UTF8, "application/json"));
            sseResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var events = ParseSse(await sseResp.Content.ReadAsStringAsync());

            chatClient.SeenToolLists.Last().Should().Contain("list_flags");
            chatClient.SeenToolLists.Last().Should().NotContain("internal_refresh_flag");
            events.Any(e =>
                e["type"]?.GetValue<string>() == "CUSTOM" &&
                e["name"]?.GetValue<string>() == "surfacekraft.routing" &&
                e["value"]?["mode"]?.GetValue<string>() == "mcp_apps").Should().BeTrue();
            events.Any(e =>
                e["activityType"]?.GetValue<string>() == "a2ui-surface").Should().BeFalse();

            var mcpSnapshot = events.FirstOrDefault(e =>
                e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT" &&
                e["activityType"]?.GetValue<string>() == McpAppConstants.ActivityType);
            mcpSnapshot.Should().NotBeNull();
            var appId = mcpSnapshot!["content"]!["appId"]!.GetValue<string>();
            mcpSnapshot["content"]!["resourceUri"]!.GetValue<string>().Should().Be("ui://demo/feature-flags.html");

            events.Any(e =>
                e["type"]?.GetValue<string>() == "ACTIVITY_DELTA" &&
                e["activityType"]?.GetValue<string>() == McpAppConstants.ActivityType).Should().BeTrue();

            var textContentEvents = events
                .Where(e => e["type"]?.GetValue<string>() == "TEXT_MESSAGE_CONTENT")
                .ToList();
            textContentEvents.Should().NotBeEmpty();
            var distinctTextMessageIds = textContentEvents
                .Select(e => e["messageId"]?.GetValue<string>())
                .Distinct(StringComparer.Ordinal)
                .ToList();
            distinctTextMessageIds.Should().ContainSingle(
                $"streamed assistant text deltas should share one messageId, got: {string.Join(", ", events.Where(e => e["type"]?.GetValue<string>()?.StartsWith("TEXT_MESSAGE", StringComparison.Ordinal) == true).Select(e => e.ToJsonString()))}");

            // 5. rail="auto" also attaches ui:// MCP App tools alongside router-selected rails
            var autoBody = new JsonObject
            {
                ["threadId"] = "pg-auto-mcp-1",
                ["runId"] = "pg-auto-mcp-r1",
                ["messages"] = new JsonArray
                {
                    new JsonObject { ["id"] = "u2", ["role"] = "user", ["content"] = "Show prod feature flags" },
                },
                ["forwardedProps"] = new JsonObject { ["rail"] = "auto" },
            };
            var autoResp = await client.PostAsync(
                "/api/agui/agent/default/run",
                new StringContent(autoBody.ToJsonString(), Encoding.UTF8, "application/json"));
            autoResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var autoEvents = ParseSse(await autoResp.Content.ReadAsStringAsync());
            chatClient.SeenToolLists.Last().Should().Contain("list_flags");
            chatClient.SeenToolLists.Last().Should().NotContain("internal_refresh_flag");
            autoEvents.Any(e =>
                e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT" &&
                e["activityType"]?.GetValue<string>() == McpAppConstants.ActivityType).Should().BeTrue();

            // 6. Mediated /api/mcp-apps/tools/call auto-allows read-only list_flags (and app-only internal_refresh_flag) and gates write/destructive tools with confirmation tokens
            var roResp = await client.PostAsync(
                "/api/mcp-apps/tools/call",
                new StringContent(
                    new JsonObject { ["appId"] = appId, ["toolName"] = "list_flags" }.ToJsonString(),
                    Encoding.UTF8,
                    "application/json"));
            roResp.StatusCode.Should().Be(HttpStatusCode.OK);
            handle.DirectCalls.Should().Contain("list_flags");

            var appOnlyResp = await client.PostAsync(
                "/api/mcp-apps/tools/call",
                new StringContent(
                    new JsonObject { ["appId"] = appId, ["toolName"] = "internal_refresh_flag" }.ToJsonString(),
                    Encoding.UTF8,
                    "application/json"));
            appOnlyResp.StatusCode.Should().Be(HttpStatusCode.OK);
            handle.DirectCalls.Should().Contain("internal_refresh_flag");

            var writeResp = await client.PostAsync(
                "/api/mcp-apps/tools/call",
                new StringContent(
                    new JsonObject { ["appId"] = appId, ["toolName"] = "update_flag_rollout" }.ToJsonString(),
                    Encoding.UTF8,
                    "application/json"));
            writeResp.StatusCode.Should().Be(HttpStatusCode.Accepted);
            var writeToken = JsonNode.Parse(await writeResp.Content.ReadAsStringAsync())!["confirmationToken"]!.GetValue<string>();

            var confirmedResp = await client.PostAsync(
                "/api/mcp-apps/tools/call",
                new StringContent(
                    new JsonObject
                    {
                        ["appId"] = appId,
                        ["toolName"] = "update_flag_rollout",
                        ["confirmed"] = true,
                        ["confirmationToken"] = writeToken,
                    }.ToJsonString(),
                    Encoding.UTF8,
                    "application/json"));
            confirmedResp.StatusCode.Should().Be(HttpStatusCode.OK);
            handle.DirectCalls.Should().Contain("update_flag_rollout");

            var killResp = await client.PostAsync(
                "/api/mcp-apps/tools/call",
                new StringContent(
                    new JsonObject { ["appId"] = appId, ["toolName"] = "kill_flag" }.ToJsonString(),
                    Encoding.UTF8,
                    "application/json"));
            killResp.StatusCode.Should().Be(HttpStatusCode.Accepted);
            var killBody = await killResp.Content.ReadAsStringAsync();
            killBody.Should().Contain("destructive");
            var killToken = JsonNode.Parse(killBody)!["confirmationToken"]!.GetValue<string>();

            var killConfirmedResp = await client.PostAsync(
                "/api/mcp-apps/tools/call",
                new StringContent(
                    new JsonObject
                    {
                        ["appId"] = appId,
                        ["toolName"] = "kill_flag",
                        ["confirmed"] = true,
                        ["confirmationToken"] = killToken,
                    }.ToJsonString(),
                    Encoding.UTF8,
                    "application/json"));
            killConfirmedResp.StatusCode.Should().Be(HttpStatusCode.OK);
            handle.DirectCalls.Should().Contain("kill_flag");
        }
        finally
        {
            if (File.Exists(tempConfig))
            {
                File.Delete(tempConfig);
            }
        }
    }

    [Fact]
    public async Task BuiltInMcpAppsDemoServer_AutoStartsInProcess_ExposesFeatureFlagAppAndIsNonDeletable()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"mcp-apps-demo-auto-{Guid.NewGuid():N}");
        var tempConfig = Path.Combine(tempDir, "playground-mcp.json");
        var tempProviders = Path.Combine(tempDir, "providers.json");

        try
        {
            await using var factory = new WebApplicationFactory<A2uiPlaygroundAgent>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Development");
                    builder.UseSetting("OPENAI_ENDPOINT", "https://example.invalid/v1");
                    builder.UseSetting("OPENAI_MODEL", "gpt-test");
                    builder.UseSetting("OPENAI_API_KEY", "test-key");
                    builder.UseSetting("PLAYGROUND_FRONTEND_URL", "http://127.0.0.1:3199");
                    builder.UseSetting("CODE_ANALYZER_ENABLED", "false");
                    builder.UseSetting("MCP_APPS_DEMO_ENABLED", "true");
                    builder.UseSetting("PLAYGROUND_MCP_CONFIG_PATH", tempConfig);
                    builder.UseSetting("PLAYGROUND_PROVIDERS_CONFIG_PATH", tempProviders);
                });

            using var client = factory.CreateClient();

            JsonObject? demo = null;
            for (var i = 0; i < 60; i++)
            {
                var serversJson = JsonNode.Parse(await client.GetStringAsync("/api/mcp/servers"))!.AsObject();
                demo = serversJson["servers"]!.AsArray()
                    .OfType<JsonObject>()
                    .FirstOrDefault(s => s["id"]?.GetValue<string>() == McpServerRegistryService.BuiltInMcpAppsDemoId);
                if (demo?["status"]?.GetValue<string>() is "ready" or "error")
                {
                    break;
                }

                await Task.Delay(100);
            }

            demo.Should().NotBeNull();
            demo!["status"]!.GetValue<string>().Should().Be("ready", demo["statusMessage"]?.GetValue<string>() ?? string.Empty);
            demo["origin"]!.GetValue<string>().Should().Be("builtIn");
            demo["catalogScope"]!.GetValue<string>().Should().Be("playground");
            demo["transport"]!.GetValue<string>().Should().Be("stdio");

            var tools = demo["tools"]!.AsArray().OfType<JsonObject>().ToList();
            tools.Any(t =>
                t["name"]?.GetValue<string>() == "list_flags" &&
                t["uiResourceUri"]?.GetValue<string>() == "ui://demo/feature-flags.html").Should().BeTrue();
            tools.Any(t => t["name"]?.GetValue<string>() == "update_flag_rollout").Should().BeTrue();
            tools.Any(t =>
                t["name"]?.GetValue<string>() == "kill_flag" &&
                t["destructiveHint"]?.GetValue<bool>() == true).Should().BeTrue();

            // Built-in demo server cannot be deleted
            (await client.DeleteAsync($"/api/mcp/servers/{McpServerRegistryService.BuiltInMcpAppsDemoId}"))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);

            // Real in-process resource reads & stateful tool calls through IMcpAppHostBackend
            var backend = factory.Services.GetRequiredService<IMcpAppHostBackend>();
            var resource = await backend.ReadResourceAsync(
                McpServerRegistryService.BuiltInMcpAppsDemoId,
                "ui://demo/feature-flags.html");
            resource.Should().NotBeNull();
            resource!.Html.Should().Contain("Feature Flag Console");

            var toolResult = await backend.CallToolAsync(
                McpServerRegistryService.BuiltInMcpAppsDemoId,
                "list_flags",
                new JsonObject { ["environment"] = "prod" });
            toolResult.IsError.Should().BeFalse();
            toolResult.Content.Should().NotBeNull();
            toolResult.Content!.ToJsonString().Should().Contain("checkout_v2");

            var updateResult = await backend.CallToolAsync(
                McpServerRegistryService.BuiltInMcpAppsDemoId,
                "update_flag_rollout",
                new JsonObject
                {
                    ["flagKey"] = "checkout_v2",
                    ["environment"] = "prod",
                    ["rolloutPercent"] = 50,
                    ["enabled"] = true,
                });
            updateResult.IsError.Should().BeFalse();
            updateResult.Content!.ToJsonString().Should().Contain("50%");

            var auditResource = await backend.ReadResourceAsync(
                McpServerRegistryService.BuiltInMcpAppsDemoId,
                "ui://demo/flags/checkout_v2/audit.json");
            auditResource.Should().NotBeNull();
            auditResource!.Html.Should().Contain("25%");
            auditResource.Html.Should().Contain("50%");

            var killResult = await backend.CallToolAsync(
                McpServerRegistryService.BuiltInMcpAppsDemoId,
                "kill_flag",
                new JsonObject
                {
                    ["flagKey"] = "billing_webhooks",
                    ["environment"] = "prod",
                });
            killResult.IsError.Should().BeFalse();
            killResult.Content!.ToJsonString().Should().Contain("killed");
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
