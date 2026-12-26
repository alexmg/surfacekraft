using System.Diagnostics;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Diagnostics;
using Surfacekraft.A2ui.Playground.Agent;
using Surfacekraft.A2ui.Playground.Catalogs;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Surfacekraft.A2ui.Playground.Tests;

public sealed class ServiceDefaultsTelemetryTests
{
    private const string PlaygroundCatalogId = CatalogService.PlaygroundCatalogId;

    private sealed class StubStreamingChatClient(string reply) : IChatClient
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
            yield return new ChatResponseUpdate(ChatRole.Assistant, reply);
            await Task.Yield();
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    private sealed class LockedCollection<T> : ICollection<T>
    {
        private readonly Lock _gate = new();
        private readonly List<T> _items = [];

        public int Count { get { lock (_gate) return _items.Count; } }
        public bool IsReadOnly => false;

        public void Add(T item) { lock (_gate) _items.Add(item); }
        public void Clear() { lock (_gate) _items.Clear(); }
        public bool Contains(T item) { lock (_gate) return _items.Contains(item); }
        public void CopyTo(T[] array, int arrayIndex) { lock (_gate) _items.CopyTo(array, arrayIndex); }
        public bool Remove(T item) { lock (_gate) return _items.Remove(item); }

        public List<T> Snapshot()
        {
            lock (_gate)
            {
                return [.. _items];
            }
        }

        public IEnumerator<T> GetEnumerator() => Snapshot().GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class RecordingLoggerProvider : ILoggerProvider
    {
        public sealed record LogEntry(LogLevel Level, string Category, string Message, Exception? Exception);

        private readonly Lock _gate = new();
        private readonly List<LogEntry> _entries = [];

        public ILogger CreateLogger(string categoryName) => new RecordingLogger(this, categoryName);

        public List<LogEntry> Snapshot()
        {
            lock (_gate)
            {
                return [.. _entries];
            }
        }

        public void Dispose()
        {
        }

        private sealed class RecordingLogger(RecordingLoggerProvider owner, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                lock (owner._gate)
                {
                    owner._entries.Add(new LogEntry(logLevel, category, formatter(state, exception), exception));
                }
            }
        }
    }

    private sealed class TelemetryPlaygroundFactory(
        LockedCollection<Activity> exportedActivities,
        LockedCollection<Metric> exportedMetrics,
        string reply,
        RecordingLoggerProvider? loggerProvider = null) : WebApplicationFactory<A2uiPlaygroundAgent>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("OPENAI_ENDPOINT", "https://example.invalid/v1");
            builder.UseSetting("OPENAI_MODEL", "gpt-test-model");
            builder.UseSetting("OPENAI_API_KEY", "test-key");
            builder.UseSetting("PLAYGROUND_FRONTEND_URL", "http://127.0.0.1:3199");
            builder.UseSetting("CODE_ANALYZER_ENABLED", "false");
            builder.UseSetting("MCP_APPS_DEMO_ENABLED", "false");
            builder.UseSetting("PLAYGROUND_MCP_CONFIG_PATH", Path.Combine(Path.GetTempPath(), $"a2ui-telemetry-test-{Guid.NewGuid():N}", "mcp.json"));
            builder.UseSetting("PLAYGROUND_PROVIDERS_CONFIG_PATH", Path.Combine(Path.GetTempPath(), $"a2ui-telemetry-test-{Guid.NewGuid():N}", "providers.json"));
            builder.UseSetting("PLAYGROUND_MCP_ALLOW_STDIO", "false");

            if (loggerProvider is not null)
            {
                builder.ConfigureLogging(logging => logging.AddProvider(loggerProvider));
            }

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IChatClient>();
                services.AddSingleton<IChatClient>(sp =>
                    new StubStreamingChatClient(reply)
                        .AsBuilder()
                        .UseOpenTelemetry(loggerFactory: sp.GetService<ILoggerFactory>())
                        .Build(sp));

                services.ConfigureOpenTelemetryTracerProvider(tracing =>
                    tracing.AddInMemoryExporter(exportedActivities));
                services.ConfigureOpenTelemetryMeterProvider(metrics =>
                    metrics.AddInMemoryExporter(exportedMetrics));
            });
        }
    }

    [Fact]
    public async Task HealthAndAliveEndpoints_InDevelopment_ReturnHealthyBeforeFrontendCatchAll()
    {
        var activities = new LockedCollection<Activity>();
        var metrics = new LockedCollection<Metric>();
        using var factory = new TelemetryPlaygroundFactory(activities, metrics, "");
        using var client = factory.CreateClient();

        var health = await client.GetAsync("/health");
        health.StatusCode.Should().Be(HttpStatusCode.OK);
        (await health.Content.ReadAsStringAsync()).Should().Be("Healthy");

        var alive = await client.GetAsync("/alive");
        alive.StatusCode.Should().Be(HttpStatusCode.OK);
        (await alive.Content.ReadAsStringAsync()).Should().Be("Healthy");
    }

    [Fact]
    public async Task ServiceDefaults_SubscribesToA2uiAndExtensionsAiTracingAndMetrics()
    {
        var exportedActivities = new LockedCollection<Activity>();
        var exportedMetrics = new LockedCollection<Metric>();
        const string reply = """
            <a2ui>
            root = Column([hdr], gap="md")
            hdr = Heading("Aspire Telemetry Works")
            </a2ui>
            """;

        using var factory = new TelemetryPlaygroundFactory(exportedActivities, exportedMetrics, reply);
        using var client = factory.CreateClient();

        var runInput = new JsonObject
        {
            ["threadId"] = "thread-otel-1",
            ["runId"] = "run-otel-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Say hello" },
            },
            ["forwardedProps"] = new JsonObject { ["format"] = "express" },
        };

        var runResp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(runInput.ToJsonString(), Encoding.UTF8, "application/json"));
        runResp.StatusCode.Should().Be(HttpStatusCode.OK);
        _ = await runResp.Content.ReadAsStringAsync();

        var expressPayload = new JsonObject
        {
            ["ops"] = new JsonArray
            {
                new JsonObject
                {
                    ["version"] = "1.0",
                    ["createSurface"] = new JsonObject
                    {
                        ["surfaceId"] = "otel-surface",
                        ["catalogId"] = PlaygroundCatalogId,
                        ["components"] = new JsonArray
                        {
                            new JsonObject { ["id"] = "root", ["component"] = "Column", ["children"] = new JsonArray("hdr") },
                            new JsonObject { ["id"] = "hdr", ["component"] = "Heading", ["text"] = "Hi" },
                        },
                    },
                },
            },
        };
        var expressResp = await client.PostAsync(
            "/api/express",
            new StringContent(expressPayload.ToJsonString(), Encoding.UTF8, "application/json"));
        expressResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Flush OpenTelemetry providers so InMemory exporters capture all recorded spans and metrics.
        factory.Services.GetRequiredService<TracerProvider>().ForceFlush();
        factory.Services.GetRequiredService<MeterProvider>().ForceFlush();

        var activitiesSnapshot = exportedActivities.Snapshot();
        var a2uiActivityNames = activitiesSnapshot
            .Where(a => a.Source.Name == A2uiDiagnostics.ActivitySourceName)
            .Select(a => a.OperationName)
            .ToList();

        a2uiActivityNames.Should().Contain("a2ui.catalog.load");
        a2uiActivityNames.Should().Contain("a2ui.processor.create");
        a2uiActivityNames.Should().Contain("a2ui.chat");
        a2uiActivityNames.Should().Contain("a2ui.stream");
        a2uiActivityNames.Should().Contain("a2ui.macro.expand");
        a2uiActivityNames.Should().Contain("a2ui.decompile");

        activitiesSnapshot.Should().Contain(a => a.Source.Name == "Experimental.Microsoft.Extensions.AI");

        var a2uiMetricNames = exportedMetrics.Snapshot()
            .Where(m => m.MeterName == A2uiDiagnostics.MeterName)
            .Select(m => m.Name)
            .ToList();

        a2uiMetricNames.Should().Contain("a2ui.chat.duration");
        a2uiMetricNames.Should().Contain("a2ui.chat.requests");
        a2uiMetricNames.Should().Contain("a2ui.stream.duration");
        a2uiMetricNames.Should().Contain("a2ui.stream.messages");
        a2uiMetricNames.Should().Contain("a2ui.decompile.duration");
        a2uiMetricNames.Should().Contain("a2ui.decompile.requests");
    }

    [Fact]
    public void Startup_CompletesCatalogInitializationBeforeHostReady_AndDisposesCleanly()
    {
        for (var i = 0; i < 10; i++)
        {
            var exportedActivities = new LockedCollection<Activity>();
            var exportedMetrics = new LockedCollection<Metric>();
            var loggerProvider = new RecordingLoggerProvider();

            using (var factory = new TelemetryPlaygroundFactory(
                exportedActivities,
                exportedMetrics,
                reply: "",
                loggerProvider: loggerProvider))
            {
                using var _ = factory.CreateClient();

                // Catalog initialization and OpenTelemetry capture must already be finished by the
                // time CreateClient() unblocks, before the host can be torn down.
                factory.Services.GetRequiredService<TracerProvider>().ForceFlush();

                var a2uiActivityNames = exportedActivities.Snapshot()
                    .Where(a => a.Source.Name == A2uiDiagnostics.ActivitySourceName)
                    .Select(a => a.OperationName)
                    .ToList();

                a2uiActivityNames.Should().Contain("a2ui.catalog.load");

                loggerProvider.Snapshot().Should().Contain(e =>
                    e.Level == LogLevel.Information &&
                    e.Message.Contains("A2UI Playground .NET host ready:", StringComparison.Ordinal));
            }

            loggerProvider.Snapshot()
                .Where(e => e.Level >= LogLevel.Error)
                .Should()
                .BeEmpty("host startup and immediate disposal must not log errors or ObjectDisposedException");
        }
    }

    [Fact]
    public async Task CatalogStartupHostedService_StartAsync_WhenCancelled_ThrowsBeforeResolvingServices()
    {
        var services = new ServiceCollection().BuildServiceProvider();
        var disposedLoggerFactory = LoggerFactory.Create(_ => { });
        disposedLoggerFactory.Dispose();

        var hostedService = new CatalogStartupHostedService(
            services,
            new Surfacekraft.A2ui.Playground.Configuration.PlaygroundOptions(),
            new Microsoft.Extensions.Hosting.Internal.HostingEnvironment(),
            disposedLoggerFactory);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => hostedService.StartAsync(cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
