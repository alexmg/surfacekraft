using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Surfacekraft.McpApps.Hosting.AgUi;

namespace Surfacekraft.McpApps.Tests;

public sealed class McpAppHostHardeningTests
{
    private sealed class FailingBackend : IMcpAppHostBackend
    {
        public Task<McpAppToolDescriptor?> FindToolAsync(string serverId, string toolName, CancellationToken cancellationToken = default) =>
            Task.FromResult<McpAppToolDescriptor?>(new McpAppToolDescriptor(
                serverId, "Srv", toolName, ReadOnlyHint: true, DestructiveHint: false, IsVisibleToApp: true));

        public Task<McpAppToolExecutionResult> CallToolAsync(string serverId, string toolName, JsonObject? arguments, CancellationToken cancellationToken = default) =>
            Task.FromResult(new McpAppToolExecutionResult(null, IsError: true, ErrorMessage: @"boom at C:\secret\path"));

        public Task<McpAppResourceSnapshot?> ReadResourceAsync(string serverId, string resourceUri, CancellationToken cancellationToken = default) =>
            Task.FromResult<McpAppResourceSnapshot?>(null);
    }

    private sealed class ThrowingObserver : IMcpAppBridgeObserver
    {
        public void OnBridgeDecision(string appId, string method, string serverId, string? toolOrResource, string decision, string? reason = null) =>
            throw new InvalidOperationException("observer failure");

        public void OnToolCallExecuted(string appId, string serverId, string toolName, bool isError, TimeSpan elapsed) =>
            throw new InvalidOperationException("observer failure");
    }

    private sealed class FixedSession(string? key) : IMcpAppSessionAccessor
    {
        public string? GetCurrentSessionKey() => key;
    }

    private static async Task<(WebApplication App, HttpClient Client)> StartAsync(
        Action<McpAppHostOptions>? configure = null,
        string? sessionKey = null,
        bool addThrowingObserver = false)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddMcpAppsHosting(configure);
        builder.Services.AddSingleton<IMcpAppHostBackend, FailingBackend>();
        builder.Services.AddSingleton<IMcpAppSessionAccessor>(new FixedSession(sessionKey));
        if (addThrowingObserver)
        {
            builder.Services.AddSingleton<IMcpAppBridgeObserver, ThrowingObserver>();
        }

        var app = builder.Build();
        app.MapMcpAppHostEndpoints();
        await app.StartAsync(TestContext.Current.CancellationToken);

        var snapshot = new McpAppResourceSnapshot(
            "ui://demo/app.html",
            "<html></html>",
            McpAppConstants.HtmlMimeType,
            McpAppResourceMetadata.Empty,
            McpAppCspBuilder.Build(McpAppResourceMetadata.Empty));
        app.Services.GetRequiredService<IMcpAppHostRegistry>().Register(
            new McpAppInvocationRecord("app-1", "srv", "Srv", "tool", snapshot, DateTimeOffset.UtcNow, SessionKey: sessionKey));

        return (app, app.GetTestClient());
    }

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    [Fact]
    public async Task RequireSessionBinding_RejectsAnonymousCallersOnEveryEndpoint()
    {
        var ct = TestContext.Current.CancellationToken;
        var (app, client) = await StartAsync(o => o.RequireSessionBinding = true, sessionKey: null);
        await using var _ = app;

        (await client.GetAsync("/api/mcp-apps/resource?appId=app-1", ct)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.PostAsync("/api/mcp-apps/tools/call", Json("""{"appId":"app-1","toolName":"tool"}"""), ct))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.PostAsync("/api/mcp-apps/resources/read", Json("""{"appId":"app-1","uri":"ui://x"}"""), ct))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.PostAsync("/api/mcp-apps/context", Json("""{"appId":"app-1","text":"hi"}"""), ct))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SessionMismatch_IsIndistinguishableFromUnknownAppId()
    {
        var ct = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddMcpAppsHosting();
        builder.Services.AddSingleton<IMcpAppHostBackend, FailingBackend>();
        builder.Services.AddSingleton<IMcpAppSessionAccessor>(new FixedSession("user:bob"));
        await using var app = builder.Build();
        app.MapMcpAppHostEndpoints();
        await app.StartAsync(ct);
        var snapshot = new McpAppResourceSnapshot(
            "ui://demo/app.html", "<html></html>", McpAppConstants.HtmlMimeType,
            McpAppResourceMetadata.Empty, McpAppCspBuilder.Build(McpAppResourceMetadata.Empty));
        app.Services.GetRequiredService<IMcpAppHostRegistry>().Register(
            new McpAppInvocationRecord("alice-app", "srv", "Srv", "tool", snapshot, DateTimeOffset.UtcNow, SessionKey: "user:alice"));
        var client = app.GetTestClient();

        var foreign = await client.GetAsync("/api/mcp-apps/resource?appId=alice-app", ct);
        var unknown = await client.GetAsync("/api/mcp-apps/resource?appId=does-not-exist", ct);

        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound);
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await foreign.Content.ReadAsStringAsync(ct)).Should().Be(await unknown.Content.ReadAsStringAsync(ct));
    }

    [Fact]
    public async Task ToolCallErrors_AreGenericUnlessDetailsAreEnabled()
    {
        var ct = TestContext.Current.CancellationToken;
        const string request = """{"appId":"app-1","toolName":"tool"}""";

        var (hiddenApp, hiddenClient) = await StartAsync();
        await using (hiddenApp)
        {
            var body = await (await hiddenClient.PostAsync("/api/mcp-apps/tools/call", Json(request), ct)).Content.ReadAsStringAsync(ct);
            body.Should().NotContain("secret").And.Contain("The tool call failed.");
        }

        var (shownApp, shownClient) = await StartAsync(o => o.IncludeToolErrorDetails = true);
        await using (shownApp)
        {
            var body = await (await shownClient.PostAsync("/api/mcp-apps/tools/call", Json(request), ct)).Content.ReadAsStringAsync(ct);
            body.Should().Contain("secret");
        }
    }

    [Fact]
    public async Task ObserverFailures_NeverFailTheBridgeRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (app, client) = await StartAsync(addThrowingObserver: true);
        await using var _ = app;

        var response = await client.PostAsync("/api/mcp-apps/tools/call", Json("""{"appId":"app-1","toolName":"tool"}"""), ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AbandonedStreamingEnumeration_CancelsTheInnerProducer()
    {
        var ct = TestContext.Current.CancellationToken;
        var innerCancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var inner = new EndlessChatClient(innerCancelled);
        using var client = new McpAppsChatClient(inner);

        await foreach (var _ in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "go")], cancellationToken: ct))
        {
            break;
        }

        await innerCancelled.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
    }

    private sealed class EndlessChatClient(TaskCompletionSource cancelled) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            try
            {
                while (true)
                {
                    await Task.Delay(5, cancellationToken);
                    yield return new ChatResponseUpdate(ChatRole.Assistant, "tick");
                }
            }
            finally
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    cancelled.TrySetResult();
                }
            }
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
