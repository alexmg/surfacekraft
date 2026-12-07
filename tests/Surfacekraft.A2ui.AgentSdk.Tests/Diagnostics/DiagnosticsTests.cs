using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.CatalogTransformers;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Diagnostics;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;

namespace Surfacekraft.A2ui.AgentSdk.Tests;

public sealed class DiagnosticsTests
{

    private sealed class RecordingLoggerFactory : ILoggerFactory
    {
        public ConcurrentQueue<(string Category, LogLevel Level, EventId EventId, string Message)> Entries { get; } = new();

        public void AddProvider(ILoggerProvider provider)
        {
        }

        public ILogger CreateLogger(string categoryName) => new RecordingLogger(categoryName, Entries);

        public void Dispose()
        {
        }

        private sealed class RecordingLogger(
            string category,
            ConcurrentQueue<(string Category, LogLevel Level, EventId EventId, string Message)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                entries.Enqueue((category, logLevel, eventId, formatter(state, exception)));
            }
        }
    }

    [Fact]
    public void CatalogProcessorParseStreamAndDecompile_EmitActivitiesMetricsAndLogs()
    {
        using var testRoot = new Activity("diagnostics-test-root").Start();
        var traceId = testRoot.TraceId;

        var activities = new ConcurrentQueue<Activity>();
        using var activityListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == A2uiDiagnostics.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == traceId)
                {
                    activities.Enqueue(activity);
                }
            },
        };
        ActivitySource.AddActivityListener(activityListener);

        var recordedDoubleMetrics = new ConcurrentQueue<(string Name, double Value, Dictionary<string, object?> Tags)>();
        var recordedLongMetrics = new ConcurrentQueue<(string Name, long Value, Dictionary<string, object?> Tags)>();
        using var meterListener = new MeterListener();
        meterListener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == A2uiDiagnostics.MeterName)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        meterListener.SetMeasurementEventCallback<double>((instrument, value, tags, _) =>
        {
            if (Activity.Current?.TraceId != traceId)
            {
                return;
            }
            var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var tag in tags) dict[tag.Key] = tag.Value;
            recordedDoubleMetrics.Enqueue((instrument.Name, value, dict));
        });
        meterListener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
        {
            if (Activity.Current?.TraceId != traceId)
            {
                return;
            }
            var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var tag in tags) dict[tag.Key] = tag.Value;
            recordedLongMetrics.Enqueue((instrument.Name, value, dict));
        });
        meterListener.Start();

        using var loggerFactory = new RecordingLoggerFactory();

        var basicCatalog = new BundledCatalogProvider(A2uiVersion.V10).Load();
        var v10Capabilities = new JsonObject
        {
            ["1.0"] = new JsonObject
            {
                ["supportedCatalogIds"] = new JsonArray(basicCatalog.CatalogId),
            },
        };
        var allowed = basicCatalog.Components.Keys.Take(5).ToList();
        if (!allowed.Contains("Column")) allowed.Add("Column");
        if (!allowed.Contains("Text")) allowed.Add("Text");

        var config = new CatalogConfig(
            basicCatalog,
            transformers: [new ComponentPruningTransformer(allowed)],
            loggerFactory: loggerFactory);
        var generator = new A2uiGenerator([config], loggerFactory: loggerFactory);

        // 1. Create processor + prompt snippet (Express)
        var processor = generator.CreateProcessor(v10Capabilities, new ExpressFormatFactory(surfaceId: "diag-1"));
        processor.PromptSnippet.Should().NotBeNullOrWhiteSpace();

        // 2. ParseResponse (valid Express)
        var validExpress = """
            <a2ui>
            root = Column([t])
            t = Text("Diagnostics work")
            </a2ui>
            """;
        var parts = processor.ParseResponse(validExpress);
        parts.OfType<A2uiPart>().Should().HaveCount(1);

        // 3. ParseResponse (invalid Express -> error span, metric, warning log)
        var invalidExpress = "<a2ui>\nroot = UnknownDiagWidget()\n</a2ui>";
        Action parseInvalid = () => processor.ParseResponse(invalidExpress);
        parseInvalid.Should().Throw<A2uiError>();

        // 4. OpenStream (valid + rejected block)
        var stream = processor.OpenStream(wrapped: true, afterRejectedBlock: "continue");
        var streamedParts = new List<StreamPart>();
        streamedParts.AddRange(stream.Feed("<a2ui>\nroot = Column([t])\n"));
        streamedParts.AddRange(stream.Feed("t = Text(\"Streamed\")\n</a2ui>\n"));
        streamedParts.AddRange(stream.Feed("<a2ui>\nroot = BadWidget()\n</a2ui>"));
        streamedParts.AddRange(stream.Close());
        streamedParts.OfType<A2uiPart>().Should().NotBeEmpty();
        streamedParts.OfType<ErrorPart>().Should().HaveCount(1);

        // 5. DirectJson processor
        var jsonProcessor = generator.CreateProcessor(v10Capabilities, new DirectJsonFormatFactory());
        var messages = parts.OfType<A2uiPart>().SelectMany(p => p.A2ui).ToList();

        // 6. Validator span (valid + invalid)
        var validator = new A2uiValidator(config.TransformedCatalog);
        var validatorMessages = new JsonArray
        {
            new JsonObject
            {
                ["version"] = "v1.0",
                ["createSurface"] = new JsonObject
                {
                    ["surfaceId"] = "diag-val",
                    ["catalogId"] = config.TransformedCatalog.CatalogId,
                },
            },
            new JsonObject
            {
                ["version"] = "v1.0",
                ["updateComponents"] = new JsonObject
                {
                    ["surfaceId"] = "diag-val",
                    ["components"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["id"] = "root",
                            ["component"] = "Text",
                            ["text"] = "Validated",
                        },
                    },
                },
            },
        };
        validator.Validate(validatorMessages);

        // 7. ExpressDecompiler (valid + invalid)
        var decompiler = new ExpressDecompiler([config.TransformedCatalog], "1.0", loggerFactory: loggerFactory);
        var expressOut = decompiler.Decompile(messages);
        expressOut.Should().Contain("Text(\"Diagnostics work\")");

        var invalidOps = new List<JsonObject>
        {
            new()
            {
                ["version"] = "1.0",
                ["createSurface"] = new JsonObject
                {
                    ["surfaceId"] = "s1",
                    ["catalogId"] = "https://unknown.example/catalog",
                    ["components"] = new JsonArray
                    {
                        new JsonObject { ["id"] = "root", ["component"] = "Text", ["text"] = "hi" },
                    },
                },
            },
        };
        Action decompileInvalid = () => decompiler.Decompile(invalidOps);
        decompileInvalid.Should().Throw<ExpressValidationError>();

        // Verify Activities
        var activityList = activities.ToList();
        var operationNames = activityList.Select(a => a.OperationName).ToList();
        operationNames.Should().Contain("a2ui.catalog.load");
        operationNames.Should().Contain("a2ui.processor.create");
        operationNames.Should().Contain("a2ui.parse");
        operationNames.Should().Contain("a2ui.stream");
        operationNames.Should().Contain("a2ui.validate");
        operationNames.Should().Contain("a2ui.decompile");

        var parseOk = activityList.First(a => a.OperationName == "a2ui.parse" && a.Status != ActivityStatusCode.Error);
        parseOk.GetTagItem("a2ui.format").Should().Be("express");
        parseOk.GetTagItem("a2ui.blocks.count").Should().Be(1);

        var parseErr = activityList.First(a => a.OperationName == "a2ui.parse" && a.Status == ActivityStatusCode.Error);
        parseErr.GetTagItem("a2ui.error.code").Should().NotBeNull();

        var streamSpan = activityList.First(a => a.OperationName == "a2ui.stream");
        streamSpan.GetTagItem("a2ui.stream.chunks").Should().Be(3);
        streamSpan.GetTagItem("a2ui.stream.rejected_blocks").Should().Be(1);

        var jsonCreate = activityList.Last(a => a.OperationName == "a2ui.processor.create");
        jsonCreate.GetTagItem("a2ui.format").Should().Be("direct_json");

        // Verify Metrics
        var longList = recordedLongMetrics.ToList();
        var doubleList = recordedDoubleMetrics.ToList();
        longList.Any(m => m.Name == "a2ui.parse.requests" && Equals(m.Tags["a2ui.result"], "ok")).Should().BeTrue();
        longList.Any(m => m.Name == "a2ui.parse.requests" && Equals(m.Tags["a2ui.result"], "error")).Should().BeTrue();
        longList.Any(m => m.Name == "a2ui.stream.messages" && m.Value > 0).Should().BeTrue();
        longList.Any(m => m.Name == "a2ui.stream.rejected_blocks" && m.Value == 1).Should().BeTrue();
        longList.Any(m => m.Name == "a2ui.decompile.requests" && Equals(m.Tags["a2ui.result"], "ok")).Should().BeTrue();
        longList.Any(m => m.Name == "a2ui.decompile.requests" && Equals(m.Tags["a2ui.result"], "error")).Should().BeTrue();

        doubleList.Any(m => m.Name == "a2ui.parse.duration").Should().BeTrue();
        doubleList.Any(m => m.Name == "a2ui.stream.duration").Should().BeTrue();
        doubleList.Any(m => m.Name == "a2ui.decompile.duration").Should().BeTrue();

        // Verify Structured Logs
        var logs = loggerFactory.Entries.ToList();
        logs.Any(l => l.EventId.Id == 1001 && l.Level == LogLevel.Information).Should().BeTrue(); // CatalogLoaded
        logs.Any(l => l.EventId.Id == 1002 && l.Level == LogLevel.Information).Should().BeTrue(); // ProcessorCreated
        logs.Any(l => l.EventId.Id == 1003 && l.Level == LogLevel.Debug).Should().BeTrue();       // PromptSnippetGenerated
        logs.Any(l => l.EventId.Id == 1004 && l.Level == LogLevel.Debug).Should().BeTrue();       // ParseCompleted
        logs.Any(l => l.EventId.Id == 1005 && l.Level == LogLevel.Warning).Should().BeTrue();     // ParseFailed
        logs.Any(l => l.EventId.Id == 1006 && l.Level == LogLevel.Debug).Should().BeTrue();       // StreamOpened
        logs.Any(l => l.EventId.Id == 1007 && l.Level == LogLevel.Warning).Should().BeTrue();     // StreamRejectedBlock
        logs.Any(l => l.EventId.Id == 1008 && l.Level == LogLevel.Debug).Should().BeTrue();       // StreamClosed
        logs.Any(l => l.EventId.Id == 1009 && l.Level == LogLevel.Debug).Should().BeTrue();       // DecompileCompleted
        logs.Any(l => l.EventId.Id == 1010 && l.Level == LogLevel.Warning).Should().BeTrue();     // DecompileFailed
    }
}
