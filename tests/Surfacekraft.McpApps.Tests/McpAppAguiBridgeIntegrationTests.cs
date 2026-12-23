using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Surfacekraft.A2ui.Hosting.AgUi;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

namespace Surfacekraft.McpApps.Tests;

public sealed class McpAppAguiBridgeIntegrationTests
{
    private sealed class StubBackend : IMcpAppHostBackend
    {
        public Dictionary<(string ServerId, string ToolName), McpAppToolDescriptor> Tools { get; } = new();
        public Dictionary<(string ServerId, string Uri), McpAppResourceSnapshot> Resources { get; } = new();
        public List<(string ServerId, string ToolName, JsonObject? Args)> ExecutedCalls { get; } = [];

        public Task<McpAppToolDescriptor?> FindToolAsync(
            string serverId,
            string toolName,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Tools.TryGetValue((serverId, toolName), out var d) ? d : null);

        public Task<McpAppToolExecutionResult> CallToolAsync(
            string serverId,
            string toolName,
            JsonObject? arguments,
            CancellationToken cancellationToken = default)
        {
            ExecutedCalls.Add((serverId, toolName, arguments));
            return Task.FromResult(new McpAppToolExecutionResult(
                new JsonObject
                {
                    ["content"] = new JsonArray
                    {
                        (JsonNode)new JsonObject
                        {
                            ["type"] = "text",
                            ["text"] = $"Executed {toolName} on {serverId}",
                        },
                    },
                },
                IsError: false));
        }

        public Task<McpAppResourceSnapshot?> ReadResourceAsync(
            string serverId,
            string resourceUri,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Resources.TryGetValue((serverId, resourceUri), out var r) ? r : null);
    }

    private sealed class DummySession : AgentSession;

    private sealed class ToolInvokingDummyAgent(AIFunction toolToInvoke) : AIAgent
    {
        public override string? Name => "default";

        protected override ValueTask<AgentSession> CreateSessionCoreAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<AgentSession>(new DummySession());

        protected override ValueTask<AgentSession> DeserializeSessionCoreAsync(
            System.Text.Json.JsonElement serializedState,
            System.Text.Json.JsonSerializerOptions? jsonSerializerOptions = null,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<AgentSession>(new DummySession());

        protected override ValueTask<System.Text.Json.JsonElement> SerializeSessionCoreAsync(
            AgentSession session,
            System.Text.Json.JsonSerializerOptions? jsonSerializerOptions = null,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(System.Text.Json.JsonDocument.Parse("{}").RootElement.Clone());

        protected override async Task<AgentResponse> RunCoreAsync(
            IEnumerable<ChatMessage> messages,
            AgentSession? session = null,
            AgentRunOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var updates = new List<AgentResponseUpdate>();
            await foreach (var u in RunCoreStreamingAsync(messages, session, options, cancellationToken))
            {
                updates.Add(u);
            }

            return updates.ToAgentResponse();
        }

        protected override async IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(
            IEnumerable<ChatMessage> messages,
            AgentSession? session = null,
            AgentRunOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var result = await toolToInvoke.InvokeAsync(
                new AIFunctionArguments(new Dictionary<string, object?> { ["city"] = "Melbourne" }),
                cancellationToken);
            yield return A2uiSurfaceEmitter.Text($"Fallback text: {result}");
        }
    }

    [Fact]
    public async Task BridgeAgent_EmitsMcpAppSnapshotAndDelta_AndEndpointsMediateToolCalls()
    {
        var backend = new StubBackend();
        var html = "<!doctype html><html><body><h1>Weather App</h1></body></html>";
        var snapshot = new McpAppResourceSnapshot(
            "ui://weather/widget.html",
            html,
            McpAppConstants.HtmlMimeType,
            McpAppResourceMetadata.Empty,
            McpAppCspBuilder.Build(McpAppResourceMetadata.Empty));

        backend.Resources[("weather-srv", "ui://weather/widget.html")] = snapshot;
        backend.Tools[("weather-srv", "get_forecast")] = new McpAppToolDescriptor("weather-srv", "Weather Server", "get_forecast", ReadOnlyHint: true);
        backend.Tools[("weather-srv", "save_alert")] = new McpAppToolDescriptor("weather-srv", "Weather Server", "save_alert", ReadOnlyHint: false, DestructiveHint: true);
        backend.Tools[("other-srv", "peek")] = new McpAppToolDescriptor("other-srv", "Other Server", "peek", ReadOnlyHint: true);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddA2uiAguiHosting();
        builder.Services.AddMcpAppsHosting(opts =>
        {
            // Force lazy fetch on a second test if needed; keep inline here
            opts.InlineHtmlMaxBytes = 64 * 1024;
        });
        builder.Services.AddSingleton<IMcpAppHostBackend>(backend);
        builder.Services.AddSingleton(sp =>
        {
            var rawTool = AIFunctionFactory.Create((string city) => $"Sunny in {city}, 22C", "get_forecast");
            var wrapped = new McpAppToolWrapper(
                rawTool,
                serverId: "weather-srv",
                serverName: "Weather Server",
                rawToolName: "get_forecast",
                toolMetadata: new McpAppToolMetadata("ui://weather/widget.html", []),
                resourceLoader: (uri, ct) => backend.ReadResourceAsync("weather-srv", uri, ct),
                registry: sp.GetRequiredService<IMcpAppHostRegistry>(),
                options: sp.GetRequiredService<McpAppHostOptions>());

            return new McpAppAguiBridgeAgent(new ToolInvokingDummyAgent(wrapped));
        });

        var app = builder.Build();
        app.UseAguiActivityMessageCompatibility("/api/agui/agent/default/run");
        app.MapAGUIServer(
            "/api/agui/agent/default/run",
            (HttpContext ctx) => ctx.RequestServices.GetRequiredService<McpAppAguiBridgeAgent>());
        app.MapMcpAppHostEndpoints();

        await app.StartAsync();
        await using var _ = app;
        using var client = app.GetTestClient();

        // 1. Run AG-UI turn -> emits mcp-app ACTIVITY_SNAPSHOT + ACTIVITY_DELTA + fallback text
        var runBody = new JsonObject
        {
            ["threadId"] = "mcp-t1",
            ["runId"] = "mcp-r1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Check Melbourne weather" },
            },
        };
        var sseResp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runBody.ToJsonString(), Encoding.UTF8, "application/json"));
        sseResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var sseText = await sseResp.Content.ReadAsStringAsync();

        var events = new List<JsonObject>();
        foreach (var line in sseText.Split('\n'))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("data:", StringComparison.Ordinal)) continue;
            var json = trimmed["data:".Length..].Trim();
            if (json.Length == 0 || json == "[DONE]") continue;
            if (JsonNode.Parse(json) is JsonObject obj) events.Add(obj);
        }

        var snapshotEvent = events.FirstOrDefault(e =>
            e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT" &&
            e["activityType"]?.GetValue<string>() == McpAppConstants.ActivityType);
        snapshotEvent.Should().NotBeNull();
        var appId = snapshotEvent!["content"]!["appId"]!.GetValue<string>();
        snapshotEvent["content"]!["html"]!.GetValue<string>().Should().Be(html);
        snapshotEvent["content"]!["toolInput"]!["city"]!.GetValue<string>().Should().Be("Melbourne");

        var deltaEvent = events.FirstOrDefault(e =>
            e["type"]?.GetValue<string>() == "ACTIVITY_DELTA" &&
            e["activityType"]?.GetValue<string>() == McpAppConstants.ActivityType);
        deltaEvent.Should().NotBeNull();
        deltaEvent!.ToJsonString().Should().Contain("Sunny in Melbourne, 22C");

        // 2. GET /api/mcp-apps/resource?appId=... returns HTML + CSP header
        var resourceResp = await client.GetAsync($"/api/mcp-apps/resource?appId={appId}");
        resourceResp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await resourceResp.Content.ReadAsStringAsync()).Should().Be(html);
        resourceResp.Headers.TryGetValues("Content-Security-Policy", out var cspVals).Should().BeTrue();
        cspVals!.First().Should().Contain("default-src 'none'");

        // 3. POST /api/mcp-apps/tools/call -> read-only auto-allowed
        var roResp = await client.PostAsync(
            "/api/mcp-apps/tools/call",
            new StringContent(
                new JsonObject { ["appId"] = appId, ["toolName"] = "get_forecast" }.ToJsonString(),
                Encoding.UTF8,
                "application/json"));
        roResp.StatusCode.Should().Be(HttpStatusCode.OK);
        backend.ExecutedCalls.Should().ContainSingle(c => c.ToolName == "get_forecast");

        // 4. POST /api/mcp-apps/tools/call -> destructive requires confirmation (202)
        var writeResp = await client.PostAsync(
            "/api/mcp-apps/tools/call",
            new StringContent(
                new JsonObject { ["appId"] = appId, ["toolName"] = "save_alert" }.ToJsonString(),
                Encoding.UTF8,
                "application/json"));
        writeResp.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var writeJson = JsonNode.Parse(await writeResp.Content.ReadAsStringAsync())!.AsObject();
        writeJson["status"]!.GetValue<string>().Should().Be("confirmation_required");

        // 5. POST /api/mcp-apps/tools/call with confirmed=true -> executes (200)
        var confirmedResp = await client.PostAsync(
            "/api/mcp-apps/tools/call",
            new StringContent(
                new JsonObject { ["appId"] = appId, ["toolName"] = "save_alert", ["confirmed"] = true }.ToJsonString(),
                Encoding.UTF8,
                "application/json"));
        confirmedResp.StatusCode.Should().Be(HttpStatusCode.OK);
        backend.ExecutedCalls.Should().Contain(c => c.ToolName == "save_alert");

        // 6. POST /api/mcp-apps/tools/call cross-server -> denied (403)
        var crossResp = await client.PostAsync(
            "/api/mcp-apps/tools/call",
            new StringContent(
                new JsonObject { ["appId"] = appId, ["serverId"] = "other-srv", ["toolName"] = "peek" }.ToJsonString(),
                Encoding.UTF8,
                "application/json"));
        crossResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 7. POST /api/mcp-apps/resources/read -> owning server succeeds, cross-server denied
        var readOk = await client.PostAsync(
            "/api/mcp-apps/resources/read",
            new StringContent(
                new JsonObject { ["appId"] = appId, ["uri"] = "ui://weather/widget.html" }.ToJsonString(),
                Encoding.UTF8,
                "application/json"));
        readOk.StatusCode.Should().Be(HttpStatusCode.OK);
        (await readOk.Content.ReadAsStringAsync()).Should().Contain("Weather App");

        var readDenied = await client.PostAsync(
            "/api/mcp-apps/resources/read",
            new StringContent(
                new JsonObject { ["appId"] = appId, ["serverId"] = "other-srv", ["uri"] = "ui://weather/widget.html" }.ToJsonString(),
                Encoding.UTF8,
                "application/json"));
        readDenied.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ToolWrapper_FallsBackTransparentlyWhenNoEventSinkIsActive()
    {
        var rawTool = AIFunctionFactory.Create((string city) => $"Cloudy in {city}", "get_forecast");
        var registry = new InMemoryMcpAppHostRegistry();
        var loaderCalled = false;
        var wrapped = new McpAppToolWrapper(
            rawTool,
            serverId: "weather-srv",
            serverName: "Weather Server",
            rawToolName: "get_forecast",
            toolMetadata: new McpAppToolMetadata("ui://weather/widget.html", []),
            resourceLoader: (_, _) =>
            {
                loaderCalled = true;
                return Task.FromResult<McpAppResourceSnapshot?>(null);
            },
            registry: registry,
            options: new McpAppHostOptions());

        var result = await wrapped.InvokeAsync(new AIFunctionArguments(new Dictionary<string, object?> { ["city"] = "Sydney" }));
        result?.ToString().Should().Be("Cloudy in Sydney");
        loaderCalled.Should().BeFalse();
    }
}
