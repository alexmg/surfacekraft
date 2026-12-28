using System.IO.Pipelines;
using System.Text.Json;
using System.Text.Json.Nodes;
using AGUI.Abstractions;
using AwesomeAssertions;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.Abstractions;
using Surfacekraft.McpApps.Hosting.AgUi;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

namespace Surfacekraft.McpApps.Tests;

public sealed class McpAppClientIntegrationTests
{
    private sealed class InProcessServer(IHost host, Pipe clientToServer, Pipe serverToClient) : IAsyncDisposable
    {
        public int HtmlReads;

        public StreamClientTransport CreateTransport() =>
            new(clientToServer.Writer.AsStream(), serverToClient.Reader.AsStream());

        public async ValueTask DisposeAsync()
        {
            await host.StopAsync();
            host.Dispose();
        }
    }

    private static async Task<InProcessServer> StartServerAsync(CancellationToken ct)
    {
        var clientToServer = new Pipe();
        var serverToClient = new Pipe();
        InProcessServer? holder = null;

        var hostBuilder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        hostBuilder.Services
            .AddMcpServer(o => o.ServerInfo = new() { Name = "test-server", Version = "1.0.0" })
            .WithStreamServerTransport(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream())
            .WithListToolsHandler((_, _) => ValueTask.FromResult(new ListToolsResult
            {
                Tools =
                [
                    new Tool
                    {
                        Name = "open_board",
                        Description = "Opens the board.",
                        InputSchema = JsonDocument.Parse("""{"type":"object"}""").RootElement.Clone(),
                        Meta = new JsonObject
                        {
                            ["ui"] = new JsonObject { ["resourceUri"] = "ui://board/index.html" },
                        },
                    },
                    new Tool
                    {
                        Name = "touch",
                        Description = "Signals that the resource list changed.",
                        InputSchema = JsonDocument.Parse("""{"type":"object"}""").RootElement.Clone(),
                    },
                ],
            }))
            .WithCallToolHandler(async (req, token) =>
            {
                if (req.Params?.Name == "touch")
                {
                    await req.Server.SendNotificationAsync(NotificationMethods.ResourceListChangedNotification, token);
                }

                return new CallToolResult { Content = [new TextContentBlock { Text = "ok" }] };
            })
            .WithReadResourceHandler((req, _) =>
            {
                Interlocked.Increment(ref holder!.HtmlReads);
                return ValueTask.FromResult(new ReadResourceResult
                {
                    Contents =
                    [
                        new TextResourceContents
                        {
                            Uri = req.Params?.Uri ?? "ui://board/index.html",
                            MimeType = McpAppConstants.HtmlMimeType,
                            Text = "<!doctype html><html><body>Board</body></html>",
                        },
                    ],
                });
            });

        var host = hostBuilder.Build();
        holder = new InProcessServer(host, clientToServer, serverToClient);
        await host.StartAsync(ct);
        return holder;
    }

    [Fact]
    public async Task ResourceListChanged_InvalidatesCachedUiResources()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(ct);
        await using var client = await McpClient.CreateAsync(
            server.CreateTransport(),
            new McpClientOptions { Capabilities = McpAppMetadataReader.CreateClientCapabilities() },
            cancellationToken: ct);

        var backend = new McpClientAppHostBackend(new InMemoryMcpAppHostRegistry());
        await backend.RegisterClientAsync("board", "Board", client, ct);

        await backend.ReadResourceAsync("board", "ui://board/index.html", ct);
        await backend.ReadResourceAsync("board", "ui://board/index.html", ct);
        server.HtmlReads.Should().Be(1, "the second read is served from the cache");

        await backend.CallToolAsync("board", "touch", null, ct);

        // The notification is asynchronous: poll until the cache entry is invalidated and re-read.
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (server.HtmlReads < 2 && DateTime.UtcNow < deadline)
        {
            await backend.ReadResourceAsync("board", "ui://board/index.html", ct);
            await Task.Delay(25, ct);
        }

        server.HtmlReads.Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task AddMcpAppClient_ConnectsAtStartup_AndExposesModelTools()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var server = await StartServerAsync(ct);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMcpAppClient("board", "Board", _ => server.CreateTransport());
        await using var provider = services.BuildServiceProvider();

        foreach (var hosted in provider.GetServices<IHostedService>())
        {
            await hosted.StartAsync(ct);
        }

        var backend = provider.GetRequiredService<McpClientAppHostBackend>();
        backend.GetModelTools().Select(t => t.Name).Should().BeEquivalentTo("open_board", "touch");
        provider.GetRequiredService<IMcpAppHostBackend>().Should().BeSameAs(backend);

        foreach (var hosted in provider.GetServices<IHostedService>())
        {
            await hosted.StopAsync(ct);
        }

        backend.GetModelTools().Should().BeEmpty();
    }

    [Fact]
    public async Task ActiveRunRegistryStop_CancelsAnInFlightMcpAppToolAndMarksItCancelled()
    {
        var ct = TestContext.Current.CancellationToken;
        var registry = new InMemoryMcpAppHostRegistry();
        var runRegistry = new ActiveRunRegistry();

        var wrapper = new McpAppToolWrapper(
            innerFunction: AIFunctionFactory.Create(
                async (CancellationToken token) =>
                {
                    await Task.Delay(TimeSpan.FromSeconds(30), token);
                    return "never";
                },
                name: "slow_app"),
            serverId: "demo",
            serverName: "Demo",
            rawToolName: "slow_app",
            toolMetadata: new McpAppToolMetadata("ui://cancel/demo", ["model", "app"]),
            resourceLoader: (_, _) => Task.FromResult<McpAppResourceSnapshot?>(new McpAppResourceSnapshot(
                "ui://cancel/demo",
                "<html></html>",
                McpAppConstants.HtmlMimeType,
                McpAppResourceMetadata.Empty,
                McpAppCspBuilder.Build(McpAppResourceMetadata.Empty))),
            registry: registry,
            options: new McpAppHostOptions());

        var events = new List<AIContent>();
        using var scope = McpAppEventContext.BeginScope(events.Add);
        using var runRegistration = runRegistry.Register("thread-1", "run-1", ct);

        var invocation = wrapper.InvokeAsync(new AIFunctionArguments(), runRegistration.Token).AsTask();
        await Task.Delay(50, ct);
        runRegistry.TryStop("thread-1", "run-1").Should().BeTrue();

        var act = async () => await invocation;
        await act.Should().ThrowAsync<OperationCanceledException>();
        events.OfType<McpAppResultContent>().Single().IsCancelled.Should().BeTrue();
    }

    [Theory]
    [InlineData(McpAppCollisionPolicy.AllowBoth, true)]
    [InlineData(McpAppCollisionPolicy.SuppressSecondaryUi, false)]
    [InlineData(McpAppCollisionPolicy.PreferMcpApp, false)]
    public async Task BridgeAgent_AppliesCollisionPolicyToSecondaryUiAfterAnMcpApp(
        McpAppCollisionPolicy policy,
        bool secondaryUiExpected)
    {
        var ct = TestContext.Current.CancellationToken;
        var inner = new ScriptedAgent(
        [
            new AgentResponseUpdate(ChatRole.Assistant, "before"),
            McpAppSurfaceEmitter.ToolResultDelta("app-1", new JsonObject(), isError: false),
            SecondaryUiDelta(),
            new AgentResponseUpdate(ChatRole.Assistant, "after"),
        ]);
        var bridge = new McpAppAguiBridgeAgent(inner, new McpAppHostOptions { CollisionPolicy = policy });

        var seen = new List<AgentResponseUpdate>();
        await foreach (var update in bridge.RunStreamingAsync([new ChatMessage(ChatRole.User, "go")], cancellationToken: ct))
        {
            seen.Add(update);
        }

        var activityTypes = seen.Select(AguiConversationInspector.GetActivityType).Where(t => t is not null).ToList();
        activityTypes.Should().Contain(AguiConversationInspector.McpAppActivityType);
        activityTypes.Contains("a2ui-surface").Should().Be(secondaryUiExpected);
        seen.Select(u => u.Text).Should().Contain(["before", "after"], "assistant text is never suppressed");
    }

    private static AgentResponseUpdate SecondaryUiDelta() =>
        A2uiSurfaceEmitter.WrapEvent(new ActivityDeltaEvent
        {
            MessageId = "surface-1",
            ActivityType = "a2ui-surface",
            Patch = JsonDocument.Parse("[]").RootElement.Clone(),
        });

    private sealed class ScriptedAgent(IReadOnlyList<AgentResponseUpdate> updates) : AIAgent
    {
        private sealed class Session : AgentSession;

        protected override ValueTask<AgentSession> CreateSessionCoreAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<AgentSession>(new Session());

        protected override ValueTask<AgentSession> DeserializeSessionCoreAsync(
            JsonElement serializedState,
            JsonSerializerOptions? jsonSerializerOptions = null,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<AgentSession>(new Session());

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
            var all = new List<AgentResponseUpdate>();
            await foreach (var update in RunCoreStreamingAsync(messages, session, options, cancellationToken))
            {
                all.Add(update);
            }

            return all.ToAgentResponse();
        }

        protected override async IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(
            IEnumerable<ChatMessage> messages,
            AgentSession? session = null,
            AgentRunOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            foreach (var update in updates)
            {
                await Task.Yield();
                yield return update;
            }
        }
    }
}
