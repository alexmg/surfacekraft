using System.Diagnostics;
using System.Runtime.CompilerServices;
using AwesomeAssertions;
using Microsoft.Extensions.AI;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Surfacekraft.Abstractions;

namespace Surfacekraft.IntelligentUi.Tests;

public sealed class IntelligentUiDiagnosticsTests
{
    private sealed class BufferedInvalidThenValidClient : IChatClient
    {
        private int _attempt;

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
            await Task.Yield();
            var attempt = ++_attempt;
            if (attempt == 1)
            {
                yield return new ChatResponseUpdate(ChatRole.Assistant, [
                    new FunctionCallContent("c-bad", IntelligentUiConstants.ToolName, new Dictionary<string, object?>
                    {
                        ["initialHeight"] = 200,
                        ["html"] = "<p>bad</p>",
                        ["jsFunctions"] = "localStorage.setItem('a','b');",
                    }),
                ]);
                yield break;
            }

            yield return new ChatResponseUpdate(ChatRole.Assistant, [
                new FunctionCallContent("c-ok", IntelligentUiConstants.ToolName, new Dictionary<string, object?>
                {
                    ["initialHeight"] = 200,
                    ["html"] = "<p>ok</p>",
                }),
            ]);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    [Fact]
    public async Task IntelligentUiChatClient_EmitsOpenTelemetryActivitiesAndMetrics()
    {
        var activities = new List<Activity>();
        var metrics = new List<Metric>();

        using var tracerProvider = Sdk.CreateTracerProviderBuilder()
            .SetSampler(new AlwaysOnSampler())
            .AddSource(SurfacekraftDiagnostics.IntelligentUiSourceName)
            .AddInMemoryExporter(activities)
            .Build();
        using var meterProvider = Sdk.CreateMeterProviderBuilder()
            .AddMeter(SurfacekraftDiagnostics.IntelligentUiSourceName)
            .AddInMemoryExporter(metrics)
            .Build();

        var client = new BufferedInvalidThenValidClient()
            .AsBuilder()
            .UseIntelligentUi(opts => opts.MaxValidationRetries = 1)
            .Build();

        await foreach (var _ in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Make widget")]))
        {
        }

        tracerProvider.ForceFlush();
        meterProvider.ForceFlush();

        activities.Should().Contain(a =>
            a.Source.Name == IntelligentUiDiagnostics.ActivitySourceName &&
            a.OperationName == "intelligent_ui.widget");

        var metricNames = metrics.Select(m => m.Name).ToList();
        metricNames.Should().Contain("intelligent_ui.widget.duration");
        metricNames.Should().Contain("intelligent_ui.widget.generations");
        metricNames.Should().Contain("intelligent_ui.validation.issues");
        metricNames.Should().Contain("intelligent_ui.widget.retries");
    }
}
