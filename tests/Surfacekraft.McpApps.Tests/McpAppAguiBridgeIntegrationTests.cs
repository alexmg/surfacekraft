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
using ModelContextProtocol.Protocol;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.McpApps.Hosting.AgUi;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

namespace Surfacekraft.McpApps.Tests;

public sealed class McpAppAguiBridgeIntegrationTests
{
    private sealed class StubBackend : IMcpAppHostBackend
    {
        public Dictionary<(string ServerId, string ToolName), McpAppToolDescriptor> Tools { get; } = new();
        public Dictionary<(string ServerId, string Uri), McpAppResourceSnapshot> Resources { get; } = new();
        public Dictionary<(string ServerId, string Uri), McpAppResourceReadResult> RawResources { get; } = new();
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

        public Task<McpAppResourceReadResult?> ReadRawResourceAsync(
            string serverId,
            string resourceUri,
            CancellationToken cancellationToken = default)
        {
            if (RawResources.TryGetValue((serverId, resourceUri), out var raw))
            {
                return Task.FromResult<McpAppResourceReadResult?>(raw);
            }

            if (Resources.TryGetValue((serverId, resourceUri), out var snap))
            {
                return Task.FromResult<McpAppResourceReadResult?>(
                    new McpAppResourceReadResult(snap.ResourceUri, snap.MimeType, Text: snap.Html));
            }

            return Task.FromResult<McpAppResourceReadResult?>(null);
        }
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

        // 4. POST /api/mcp-apps/tools/call -> destructive requires confirmation (202) and issues a challenge token
        var writeResp = await client.PostAsync(
            "/api/mcp-apps/tools/call",
            new StringContent(
                new JsonObject
                {
                    ["appId"] = appId,
                    ["toolName"] = "save_alert",
                    ["arguments"] = new JsonObject { ["threshold"] = 35, ["city"] = "Melbourne" },
                }.ToJsonString(),
                Encoding.UTF8,
                "application/json"));
        writeResp.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var writeJson = JsonNode.Parse(await writeResp.Content.ReadAsStringAsync())!.AsObject();
        writeJson["status"]!.GetValue<string>().Should().Be("confirmation_required");
        var confirmationToken = writeJson["confirmationToken"]!.GetValue<string>();
        confirmationToken.Should().NotBeNullOrWhiteSpace();

        // 4b. Spoofed confirmed=true without token -> 403 token_required
        var spoofResp = await client.PostAsync(
            "/api/mcp-apps/tools/call",
            new StringContent(
                new JsonObject
                {
                    ["appId"] = appId,
                    ["toolName"] = "save_alert",
                    ["arguments"] = new JsonObject { ["threshold"] = 35, ["city"] = "Melbourne" },
                    ["confirmed"] = true,
                }.ToJsonString(),
                Encoding.UTF8,
                "application/json"));
        spoofResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        JsonNode.Parse(await spoofResp.Content.ReadAsStringAsync())!["code"]!.GetValue<string>()
            .Should().Be("token_required");

        // 4c. Tampered arguments with valid token -> 403 arguments_mismatch
        var tamperedResp = await client.PostAsync(
            "/api/mcp-apps/tools/call",
            new StringContent(
                new JsonObject
                {
                    ["appId"] = appId,
                    ["toolName"] = "save_alert",
                    ["arguments"] = new JsonObject { ["threshold"] = 99, ["city"] = "Melbourne" },
                    ["confirmed"] = true,
                    ["confirmationToken"] = confirmationToken,
                }.ToJsonString(),
                Encoding.UTF8,
                "application/json"));
        tamperedResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        JsonNode.Parse(await tamperedResp.Content.ReadAsStringAsync())!["code"]!.GetValue<string>()
            .Should().Be("arguments_mismatch");

        // 5. POST /api/mcp-apps/tools/call with confirmed=true + valid token (reordered keys) -> executes (200)
        var confirmedResp = await client.PostAsync(
            "/api/mcp-apps/tools/call",
            new StringContent(
                new JsonObject
                {
                    ["appId"] = appId,
                    ["toolName"] = "save_alert",
                    ["arguments"] = new JsonObject { ["city"] = "Melbourne", ["threshold"] = 35 },
                    ["confirmed"] = true,
                    ["confirmationToken"] = confirmationToken,
                }.ToJsonString(),
                Encoding.UTF8,
                "application/json"));
        confirmedResp.StatusCode.Should().Be(HttpStatusCode.OK);
        backend.ExecutedCalls.Should().Contain(c => c.ToolName == "save_alert");

        // 5b. Replaying the same single-use token -> 403 invalid_token
        var replayResp = await client.PostAsync(
            "/api/mcp-apps/tools/call",
            new StringContent(
                new JsonObject
                {
                    ["appId"] = appId,
                    ["toolName"] = "save_alert",
                    ["arguments"] = new JsonObject { ["city"] = "Melbourne", ["threshold"] = 35 },
                    ["confirmed"] = true,
                    ["confirmationToken"] = confirmationToken,
                }.ToJsonString(),
                Encoding.UTF8,
                "application/json"));
        replayResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        JsonNode.Parse(await replayResp.Content.ReadAsStringAsync())!["code"]!.GetValue<string>()
            .Should().Be("invalid_token");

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

    private sealed class MutableTimeProvider(DateTimeOffset initial) : TimeProvider
    {
        private DateTimeOffset _now = initial;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) => _now += delta;
    }

    private sealed class MutableSessionAccessor(string? initial) : IMcpAppSessionAccessor
    {
        public string? SessionKey { get; set; } = initial;
        public string? GetCurrentSessionKey() => SessionKey;
    }

    [Fact]
    public void RegistryAndTokenStore_EnforceSlidingTtlExpiryAndSessionBinding()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 28, 0, 0, 0, TimeSpan.Zero));
        var registry = new InMemoryMcpAppHostRegistry(maxEntries: 16, entryTtl: TimeSpan.FromMinutes(10), timeProvider: clock);
        var snapshot = new McpAppResourceSnapshot(
            "ui://demo/app.html",
            "<html></html>",
            McpAppConstants.HtmlMimeType,
            McpAppResourceMetadata.Empty,
            McpAppCspBuilder.Build(McpAppResourceMetadata.Empty));

        registry.Register(new McpAppInvocationRecord("app-1", "srv", "Srv", "tool", snapshot, clock.GetUtcNow(), SessionKey: "user:alice"));

        // Different session rejected with sessionMismatch = true
        registry.TryGetForSession("app-1", "user:bob", out var bobRecord, out var mismatch).Should().BeFalse();
        bobRecord.Should().BeNull();
        mismatch.Should().BeTrue();

        // Matching session succeeds and refreshes sliding TTL
        clock.Advance(TimeSpan.FromMinutes(8));
        registry.TryGetForSession("app-1", "user:alice", out var aliceRecord, out mismatch).Should().BeTrue();
        aliceRecord.Should().NotBeNull();
        mismatch.Should().BeFalse();

        // Expires after TTL without access
        clock.Advance(TimeSpan.FromMinutes(11));
        registry.TryGet("app-1", out _).Should().BeFalse();

        // Confirmation token expiry & session binding
        var store = new InMemoryMcpAppConfirmationTokenStore(tokenTtl: TimeSpan.FromMinutes(2), timeProvider: clock);
        var hash = McpAppArgumentsCanonicalizer.ComputeHash(new JsonObject { ["b"] = 2, ["a"] = 1 });
        var tok = store.Issue("app-1", "user:alice", "srv", "delete_all", hash);

        var wrongSession = store.TryConsume(tok, "app-1", "user:bob", "srv", "delete_all", hash);
        wrongSession.IsValid.Should().BeFalse();
        wrongSession.Status.Should().Be(McpAppConfirmationValidationStatus.SessionMismatch);

        clock.Advance(TimeSpan.FromMinutes(3));
        var expired = store.TryConsume(tok, "app-1", "user:alice", "srv", "delete_all", hash);
        expired.IsValid.Should().BeFalse();
        expired.Status.Should().Be(McpAppConfirmationValidationStatus.TokenExpired);
    }

    [Fact]
    public async Task Endpoints_EnforceSessionOwnership_AndServeBinaryBlobResources()
    {
        var backend = new StubBackend();
        var sessionAccessor = new MutableSessionAccessor("user:alice");
        var snapshot = new McpAppResourceSnapshot(
            "ui://demo/app.html",
            "<!doctype html><html><body>OK</body></html>",
            McpAppConstants.HtmlMimeType,
            McpAppResourceMetadata.Empty,
            McpAppCspBuilder.Build(McpAppResourceMetadata.Empty));

        backend.Resources[("srv", "ui://demo/app.html")] = snapshot;
        backend.RawResources[("srv", "file://data/chart.png")] = new McpAppResourceReadResult(
            "file://data/chart.png",
            "image/png",
            BlobBase64: Convert.ToBase64String([1, 2, 3, 4]));

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<IMcpAppSessionAccessor>(sessionAccessor);
        builder.Services.AddMcpAppsHosting();
        builder.Services.AddSingleton<IMcpAppHostBackend>(backend);

        var app = builder.Build();
        app.MapMcpAppHostEndpoints();
        await app.StartAsync();
        await using var _ = app;
        using var client = app.GetTestClient();

        var registry = app.Services.GetRequiredService<IMcpAppHostRegistry>();
        registry.Register(new McpAppInvocationRecord(
            "app-session-test",
            "srv",
            "Srv",
            "open_app",
            snapshot,
            DateTimeOffset.UtcNow,
            SessionKey: "user:alice"));

        // Alice can read binary blob resource
        var blobResp = await client.PostAsync(
            "/api/mcp-apps/resources/read",
            new StringContent(
                new JsonObject { ["appId"] = "app-session-test", ["uri"] = "file://data/chart.png" }.ToJsonString(),
                Encoding.UTF8,
                "application/json"));
        blobResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var blobJson = JsonNode.Parse(await blobResp.Content.ReadAsStringAsync())!.AsObject();
        var item = blobJson["contents"]!.AsArray()[0]!.AsObject();
        item["mimeType"]!.GetValue<string>().Should().Be("image/png");
        item["blob"]!.GetValue<string>().Should().Be(Convert.ToBase64String([1, 2, 3, 4]));
        item.ContainsKey("text").Should().BeFalse();

        // Bob is denied access to Alice's appId across /resource and /resources/read
        sessionAccessor.SessionKey = "user:bob";
        var bobResource = await client.GetAsync("/api/mcp-apps/resource?appId=app-session-test");
        bobResource.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var bobRead = await client.PostAsync(
            "/api/mcp-apps/resources/read",
            new StringContent(
                new JsonObject { ["appId"] = "app-session-test", ["uri"] = "file://data/chart.png" }.ToJsonString(),
                Encoding.UTF8,
                "application/json"));
        bobRead.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public void ConvertToolResultToJson_PreservesImageAudioEmbeddedAndLinkContentBlocks()
    {
        var callResult = new CallToolResult
        {
            Content =
            [
                new TextContentBlock { Text = "summary" },
                ImageContentBlock.FromBytes(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, "image/png"),
                AudioContentBlock.FromBytes(new byte[] { 0x01, 0x02 }, "audio/wav"),
                new EmbeddedResourceBlock
                {
                    Resource = new BlobResourceContents
                    {
                        Uri = "file://report.bin",
                        MimeType = "application/octet-stream",
                        Blob = Encoding.UTF8.GetBytes("AQID"),
                    },
                },
                new ResourceLinkBlock
                {
                    Uri = "https://example.com/doc",
                    Name = "doc",
                    Title = "Documentation",
                    MimeType = "text/html",
                    Size = 512,
                },
            ],
        };

        var (node, isError) = McpAppToolWrapper.ConvertToolResultToJson(callResult);
        isError.Should().BeFalse();
        var content = node["content"]!.AsArray();
        content.Should().HaveCount(5);

        content[0]!["type"]!.GetValue<string>().Should().Be("text");
        content[1]!["type"]!.GetValue<string>().Should().Be("image");
        content[1]!["mimeType"]!.GetValue<string>().Should().Be("image/png");
        content[1]!["data"]!.GetValue<string>().Should().Be(Convert.ToBase64String([0x89, 0x50, 0x4E, 0x47]));

        content[2]!["type"]!.GetValue<string>().Should().Be("audio");
        content[2]!["mimeType"]!.GetValue<string>().Should().Be("audio/wav");
        content[2]!["data"]!.GetValue<string>().Should().Be(Convert.ToBase64String([0x01, 0x02]));

        content[3]!["type"]!.GetValue<string>().Should().Be("resource");
        content[3]!["resource"]!["uri"]!.GetValue<string>().Should().Be("file://report.bin");
        content[3]!["resource"]!["blob"]!.GetValue<string>().Should().Be("AQID");

        content[4]!["type"]!.GetValue<string>().Should().Be("resource_link");
        content[4]!["uri"]!.GetValue<string>().Should().Be("https://example.com/doc");
        content[4]!["size"]!.GetValue<long>().Should().Be(512);
    }

    [Fact]
    public void McpAppToolFilter_ExcludesAppOnlyToolsFromModelVisibility()
    {
        var tools = new (string Name, McpAppToolMetadata? Meta)[]
        {
            ("plain_tool", null),
            ("dual_tool", new McpAppToolMetadata("ui://app/a.html", ["model", "app"])),
            ("app_only_tool", new McpAppToolMetadata("ui://app/b.html", ["app"])),
            ("model_only_tool", new McpAppToolMetadata("ui://app/c.html", ["model"])),
        };

        var modelVisible = McpAppToolFilter.FilterForModel(tools, t => t.Meta).Select(t => t.Name).ToList();
        modelVisible.Should().Equal("plain_tool", "dual_tool", "model_only_tool");
        McpAppToolFilter.IsVisibleToApp(tools[2].Meta).Should().BeTrue();
        McpAppToolFilter.IsVisibleToApp(tools[3].Meta).Should().BeFalse();
    }
}
