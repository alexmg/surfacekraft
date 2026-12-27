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
            var weatherFn = AIFunctionFactory.Create(
                (string city) => $"{{\"city\":\"{city}\",\"temperature\":22,\"unit\":\"C\"}}",
                "get_weather");
            var alertFn = AIFunctionFactory.Create(
                (string city) => $"{{\"ok\":true,\"city\":\"{city}\"}}",
                "set_weather_alert");

            Tools =
            [
                new McpDiscoveredTool(
                    Function: weatherFn,
                    Name: "get_weather",
                    Title: "Weather Forecast",
                    Description: "Get weather",
                    ReadOnlyHint: true,
                    DestructiveHint: false,
                    IdempotentHint: true,
                    OpenWorldHint: false,
                    UiMetadata: new McpAppToolMetadata("ui://demo/weather-card.html", [])),
                new McpDiscoveredTool(
                    Function: alertFn,
                    Name: "set_weather_alert",
                    Title: "Set Weather Alert",
                    Description: "Arm weather alert",
                    ReadOnlyHint: false,
                    DestructiveHint: false,
                    IdempotentHint: false,
                    OpenWorldHint: false),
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

            var weatherTool = options?.Tools?.OfType<AIFunction>().FirstOrDefault(t => t.Name == "get_weather");
            if (weatherTool is not null)
            {
                await weatherTool.InvokeAsync(
                    new AIFunctionArguments(new Dictionary<string, object?> { ["city"] = "Melbourne" }),
                    cancellationToken);
                yield return new ChatResponseUpdate(ChatRole.Assistant, "Showing live Melbourne weather in the MCP App.");
                yield break;
            }

            yield return new ChatResponseUpdate(ChatRole.Assistant, "<a2ui>\nroot = Text(\"Weather loaded\")\n</a2ui>");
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
                                Id = "weather-demo",
                                Name = "Weather Demo",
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
                "ui://demo/weather-card.html",
                "<!doctype html><html><body>Weather MCP App</body></html>",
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
                    .FirstOrDefault(s => s["id"]?.GetValue<string>() == "weather-demo");
                if (demo?["status"]?.GetValue<string>() == "ready")
                {
                    break;
                }

                await Task.Delay(50);
            }

            serversJson!.ToJsonString().Should().Contain("ui://demo/weather-card.html");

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

            chatClient.SeenToolLists.Last().Should().NotContain("get_weather");
            chatClient.SeenToolLists.Last().Should().Contain("set_weather_alert");
            a2uiEvents.Any(e =>
                e["activityType"]?.GetValue<string>() == McpAppConstants.ActivityType).Should().BeFalse();

            // 4. rail="mcp-apps" isolates MCP Apps: emits surfacekraft.routing(mcp_apps) + mcp-app snapshot/delta with zero A2UI surface collision
            var runBody = new JsonObject
            {
                ["threadId"] = "pg-mcp-1",
                ["runId"] = "pg-mcp-r1",
                ["messages"] = new JsonArray
                {
                    new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Check Melbourne weather" },
                },
                ["forwardedProps"] = new JsonObject { ["rail"] = "mcp-apps" },
            };
            var sseResp = await client.PostAsync(
                "/api/agui/agent/default/run",
                new StringContent(runBody.ToJsonString(), Encoding.UTF8, "application/json"));
            sseResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var events = ParseSse(await sseResp.Content.ReadAsStringAsync());

            chatClient.SeenToolLists.Last().Should().Contain("get_weather");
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
            mcpSnapshot["content"]!["resourceUri"]!.GetValue<string>().Should().Be("ui://demo/weather-card.html");

            events.Any(e =>
                e["type"]?.GetValue<string>() == "ACTIVITY_DELTA" &&
                e["activityType"]?.GetValue<string>() == McpAppConstants.ActivityType).Should().BeTrue();

            // 5. rail="auto" also attaches ui:// MCP App tools alongside router-selected rails
            var autoBody = new JsonObject
            {
                ["threadId"] = "pg-auto-mcp-1",
                ["runId"] = "pg-auto-mcp-r1",
                ["messages"] = new JsonArray
                {
                    new JsonObject { ["id"] = "u2", ["role"] = "user", ["content"] = "Check Melbourne weather" },
                },
                ["forwardedProps"] = new JsonObject { ["rail"] = "auto" },
            };
            var autoResp = await client.PostAsync(
                "/api/agui/agent/default/run",
                new StringContent(autoBody.ToJsonString(), Encoding.UTF8, "application/json"));
            autoResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var autoEvents = ParseSse(await autoResp.Content.ReadAsStringAsync());
            chatClient.SeenToolLists.Last().Should().Contain("get_weather");
            autoEvents.Any(e =>
                e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT" &&
                e["activityType"]?.GetValue<string>() == McpAppConstants.ActivityType).Should().BeTrue();

            // 6. Mediated /api/mcp-apps/tools/call auto-allows read-only get_weather and gates set_weather_alert
            var roResp = await client.PostAsync(
                "/api/mcp-apps/tools/call",
                new StringContent(
                    new JsonObject { ["appId"] = appId, ["toolName"] = "get_weather" }.ToJsonString(),
                    Encoding.UTF8,
                    "application/json"));
            roResp.StatusCode.Should().Be(HttpStatusCode.OK);
            handle.DirectCalls.Should().Contain("get_weather");

            var writeResp = await client.PostAsync(
                "/api/mcp-apps/tools/call",
                new StringContent(
                    new JsonObject { ["appId"] = appId, ["toolName"] = "set_weather_alert" }.ToJsonString(),
                    Encoding.UTF8,
                    "application/json"));
            writeResp.StatusCode.Should().Be(HttpStatusCode.Accepted);

            var confirmedResp = await client.PostAsync(
                "/api/mcp-apps/tools/call",
                new StringContent(
                    new JsonObject { ["appId"] = appId, ["toolName"] = "set_weather_alert", ["confirmed"] = true }.ToJsonString(),
                    Encoding.UTF8,
                    "application/json"));
            confirmedResp.StatusCode.Should().Be(HttpStatusCode.OK);
            handle.DirectCalls.Should().Contain("set_weather_alert");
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
    public async Task BuiltInMcpAppsDemoServer_AutoStartsInProcess_ExposesWeatherAppAndIsNonDeletable()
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
                t["name"]?.GetValue<string>() == "get_weather" &&
                t["uiResourceUri"]?.GetValue<string>() == "ui://demo/weather-card.html").Should().BeTrue();
            tools.Any(t => t["name"]?.GetValue<string>() == "set_weather_alert").Should().BeTrue();

            // Built-in demo server cannot be deleted
            (await client.DeleteAsync($"/api/mcp/servers/{McpServerRegistryService.BuiltInMcpAppsDemoId}"))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);

            // Real stdio resource read & tool call through IMcpAppHostBackend
            var backend = factory.Services.GetRequiredService<IMcpAppHostBackend>();
            var resource = await backend.ReadResourceAsync(
                McpServerRegistryService.BuiltInMcpAppsDemoId,
                "ui://demo/weather-card.html");
            resource.Should().NotBeNull();
            resource!.Html.Should().Contain("Weather MCP App");

            var toolResult = await backend.CallToolAsync(
                McpServerRegistryService.BuiltInMcpAppsDemoId,
                "get_weather",
                new JsonObject { ["city"] = "Melbourne", ["unit"] = "C" });
            toolResult.IsError.Should().BeFalse();
            toolResult.Content.Should().NotBeNull();
            toolResult.Content!.ToJsonString().Should().Contain("Melbourne");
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
