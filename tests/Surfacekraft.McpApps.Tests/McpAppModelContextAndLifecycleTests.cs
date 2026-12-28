using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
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
using Surfacekraft.McpApps.Hosting.AgUi;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

namespace Surfacekraft.McpApps.Tests;

public sealed class McpAppModelContextAndLifecycleTests
{
    private sealed class DummySession : AgentSession;

    private sealed class CapturingAgent(Func<CancellationToken, Task>? onRun = null) : AIAgent
    {
        public List<ChatMessage> LastMessages { get; private set; } = [];
        public string? LastExtraContext { get; private set; }
        public override string? Name => "default";

        protected override ValueTask<AgentSession> CreateSessionCoreAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<AgentSession>(new DummySession());

        protected override ValueTask<AgentSession> DeserializeSessionCoreAsync(
            JsonElement serializedState,
            JsonSerializerOptions? jsonSerializerOptions = null,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<AgentSession>(new DummySession());

        protected override ValueTask<JsonElement> SerializeSessionCoreAsync(
            AgentSession session,
            JsonSerializerOptions? jsonSerializerOptions = null,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(JsonDocument.Parse("{}").RootElement.Clone());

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
            LastMessages = messages.ToList();
            LastExtraContext = AguiConversationInspector.ExtractExtraContext(options);
            if (onRun is not null)
            {
                await onRun(cancellationToken);
            }

            yield return new AgentResponseUpdate(ChatRole.Assistant, "ok");
        }
    }

    private sealed class EmptyBackend : IMcpAppHostBackend
    {
        public Task<McpAppToolDescriptor?> FindToolAsync(string serverId, string toolName, CancellationToken cancellationToken = default) =>
            Task.FromResult<McpAppToolDescriptor?>(null);

        public Task<McpAppToolExecutionResult> CallToolAsync(string serverId, string toolName, JsonObject? arguments, CancellationToken cancellationToken = default) =>
            Task.FromResult(new McpAppToolExecutionResult(null, IsError: true));

        public Task<McpAppResourceSnapshot?> ReadResourceAsync(string serverId, string resourceUri, CancellationToken cancellationToken = default) =>
            Task.FromResult<McpAppResourceSnapshot?>(null);
    }

    private sealed class HeaderSessionAccessor(IHttpContextAccessor httpContextAccessor) : IMcpAppSessionAccessor
    {
        public string? GetCurrentSessionKey() =>
            httpContextAccessor.HttpContext?.Request.Headers["X-Test-Session"].FirstOrDefault();
    }

    [Fact]
    public void InMemoryModelContextStore_TruncatesFormatsAndClearsEmptyEntries()
    {
        var store = new InMemoryMcpAppModelContextStore(maxCharsPerApp: 20);
        store.Upsert("scope-1", new McpAppModelContextEntry(
            "app-1",
            "flags",
            "open_flags",
            "12345678901234567890-extra-truncated",
            DateTimeOffset.UtcNow));

        var entries = store.GetEntries("scope-1");
        entries.Should().HaveCount(1);
        entries[0].ContextText.Should().Be("12345678901234567890");

        var prompt = store.FormatPromptContext("scope-1");
        prompt.Should().Contain("[flags:open_flags] 12345678901234567890");

        // Upserting whitespace removes the entry
        store.Upsert("scope-1", new McpAppModelContextEntry("app-1", "flags", "open_flags", "   ", DateTimeOffset.UtcNow));
        store.GetEntries("scope-1").Should().BeEmpty();
        store.FormatPromptContext("scope-1").Should().BeNull();
    }

    [Fact]
    public async Task ContextEndpoint_AndBridgeAgent_PropagateModelContextToNextTurn_AndEnforcePolicyAndSession()
    {
        var ct = TestContext.Current.CancellationToken;
        var capturing = new CapturingAgent();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddMcpAppsHosting();
        builder.Services.AddSingleton<IMcpAppHostBackend, EmptyBackend>();
        builder.Services.AddSingleton<IMcpAppSessionAccessor, HeaderSessionAccessor>();
        builder.Services.AddSingleton<McpAppAguiBridgeAgent>(sp =>
            new McpAppAguiBridgeAgent(
                capturing,
                sp.GetService<McpAppHostOptions>(),
                sp.GetRequiredService<IMcpAppModelContextStore>(),
                sp.GetRequiredService<IMcpAppSessionAccessor>()));

        await using var app = builder.Build();
        app.MapMcpAppHostEndpoints();
        app.MapAGUIServer(
            "/api/agui/agent/default/run",
            (HttpContext ctx) => ctx.RequestServices.GetRequiredService<McpAppAguiBridgeAgent>());
        await app.StartAsync(ct);

        var registry = app.Services.GetRequiredService<IMcpAppHostRegistry>();
        var resource = new McpAppResourceSnapshot(
            "ui://flags/dashboard",
            "<html><body>Flags</body></html>",
            McpAppConstants.HtmlMimeType,
            McpAppResourceMetadata.Empty,
            McpAppCspBuilder.Build(null));
        registry.Register(new McpAppInvocationRecord(
            AppId: "app-ctx-1",
            ServerId: "flags",
            ServerName: "Flags",
            ToolName: "open_flags",
            Resource: resource,
            CreatedAt: DateTimeOffset.UtcNow,
            SessionKey: "session-a"));

        var client = app.GetTestClient();

        // Wrong session -> 403
        using (var wrongSessionReq = new HttpRequestMessage(HttpMethod.Post, "/api/mcp-apps/context"))
        {
            wrongSessionReq.Headers.Add("X-Test-Session", "session-b");
            wrongSessionReq.Content = new StringContent(
                """{"appId":"app-ctx-1","threadId":"t-ctx","text":"Selected dark-mode flag"}""",
                Encoding.UTF8,
                "application/json");
            var wrongResp = await client.SendAsync(wrongSessionReq, ct);
            wrongResp.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        // Owning session -> 200
        using (var okReq = new HttpRequestMessage(HttpMethod.Post, "/api/mcp-apps/context"))
        {
            okReq.Headers.Add("X-Test-Session", "session-a");
            okReq.Content = new StringContent(
                """{"appId":"app-ctx-1","threadId":"t-ctx","text":"Selected dark-mode flag (enabled=true)"}""",
                Encoding.UTF8,
                "application/json");
            var okResp = await client.SendAsync(okReq, ct);
            okResp.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // Next AG-UI turn on same session + thread receives injected system message with app context
        using (var runReq = new HttpRequestMessage(HttpMethod.Post, "/api/agui/agent/default/run"))
        {
            runReq.Headers.Add("X-Test-Session", "session-a");
            runReq.Content = new StringContent(
                """{"threadId":"t-ctx","runId":"r-1","messages":[{"id":"m1","role":"user","content":"What did I select?"}]}""",
                Encoding.UTF8,
                "application/json");
            var runResp = await client.SendAsync(runReq, ct);
            runResp.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        capturing.LastMessages.Should().Contain(m =>
            m.Role == ChatRole.System &&
            m.Text.Contains("Selected dark-mode flag (enabled=true)", StringComparison.Ordinal));

        // Inner agents that rebuild their prompt from RunAgentInput (A2UI, Intelligent UI widgets) read this key instead.
        capturing.LastExtraContext.Should().Contain("Selected dark-mode flag (enabled=true)");
    }

    [Fact]
    public async Task ContextEndpoint_WhenDisabledByPolicy_Returns403()
    {
        var ct = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddMcpAppsHosting(opts => opts.Policy.AllowModelContextUpdates = false);
        builder.Services.AddSingleton<IMcpAppHostBackend, EmptyBackend>();

        await using var app = builder.Build();
        app.MapMcpAppHostEndpoints();
        await app.StartAsync(ct);

        var registry = app.Services.GetRequiredService<IMcpAppHostRegistry>();
        var resource = new McpAppResourceSnapshot(
            "ui://flags/dashboard",
            "<html><body>Flags</body></html>",
            McpAppConstants.HtmlMimeType,
            McpAppResourceMetadata.Empty,
            McpAppCspBuilder.Build(null));
        registry.Register(new McpAppInvocationRecord(
            AppId: "app-ctx-disabled",
            ServerId: "flags",
            ServerName: "Flags",
            ToolName: "open_flags",
            Resource: resource,
            CreatedAt: DateTimeOffset.UtcNow));

        var client = app.GetTestClient();
        var resp = await client.PostAsync(
            "/api/mcp-apps/context",
            new StringContent("""{"appId":"app-ctx-disabled","text":"hello"}""", Encoding.UTF8, "application/json"),
            ct);

        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CancelledMcpAppToolCall_EmitsCancelledStatusDelta()
    {
        var ct = TestContext.Current.CancellationToken;
        var registry = new InMemoryMcpAppHostRegistry();
        var resource = new McpAppResourceSnapshot(
            "ui://cancel/demo",
            "<html><body>Cancel Demo</body></html>",
            McpAppConstants.HtmlMimeType,
            McpAppResourceMetadata.Empty,
            McpAppCspBuilder.Build(null));

        var innerFn = AIFunctionFactory.Create(
            async (CancellationToken token) =>
            {
                await Task.Delay(TimeSpan.FromSeconds(10), token);
                return "never";
            },
            name: "slow_app");

        var wrapper = new McpAppToolWrapper(
            innerFunction: innerFn,
            serverId: "demo",
            serverName: "Demo",
            rawToolName: "slow_app",
            toolMetadata: new McpAppToolMetadata("ui://cancel/demo", ["model", "app"]),
            resourceLoader: (_, _) => Task.FromResult<McpAppResourceSnapshot?>(resource),
            registry: registry,
            options: new McpAppHostOptions());

        var events = new List<AIContent>();
        using var scope = McpAppEventContext.BeginScope(events.Add);
        using var cancelCts = new CancellationTokenSource();
        cancelCts.CancelAfter(TimeSpan.FromMilliseconds(25));

        var act = async () => await wrapper.InvokeAsync(new AIFunctionArguments(), cancelCts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();

        var resultEvent = events.OfType<McpAppResultContent>().Single();
        resultEvent.IsCancelled.Should().BeTrue();

        var deltaUpdate = McpAppSurfaceEmitter.ToolResultDelta(
            resultEvent.AppId,
            resultEvent.ToolResult,
            resultEvent.IsError,
            resultEvent.ErrorMessage,
            resultEvent.IsCancelled);
        var chatUpdate = deltaUpdate.RawRepresentation.Should().BeOfType<ChatResponseUpdate>().Subject;
        var activityDelta = chatUpdate.RawRepresentation.Should().BeOfType<AGUI.Abstractions.ActivityDeltaEvent>().Subject;
        JsonSerializer.Serialize(activityDelta.Patch).Should().Contain("cancelled");
    }
}
