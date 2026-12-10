using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Diagnostics;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;
using AwesomeAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Surfacekraft.A2ui.Extensions.AI.Tests;

public sealed class A2uiChatClientTests
{
    private sealed class FakeStreamingChatClient : IChatClient
    {
        private readonly Queue<Func<IReadOnlyList<ChatMessage>, ChatOptions?, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>>> _handlers = new();

        public List<(IReadOnlyList<ChatMessage> Messages, ChatOptions? Options)> RecordedCalls { get; } = [];

        public void EnqueueTextReply(string reply, int chunkSize = 20)
        {
            _handlers.Enqueue((_, _, ct) => StreamChunks(reply, chunkSize, ct));
        }

        public void EnqueueHandler(
            Func<IReadOnlyList<ChatMessage>, ChatOptions?, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>> handler)
        {
            _handlers.Enqueue(handler);
        }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A2uiChatClient delegates via streaming.");

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();
            RecordedCalls.Add((list, options));
            if (_handlers.Count == 0)
            {
                throw new InvalidOperationException("No fake reply queued.");
            }

            return _handlers.Dequeue()(list, options, cancellationToken);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }

        private static async IAsyncEnumerable<ChatResponseUpdate> StreamChunks(
            string reply,
            int chunkSize,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            for (var i = 0; i < reply.Length; i += chunkSize)
            {
                ct.ThrowIfCancellationRequested();
                var slice = reply.Substring(i, Math.Min(chunkSize, reply.Length - i));
                yield return new ChatResponseUpdate(ChatRole.Assistant, slice);
                await Task.Yield();
            }
        }
    }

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

    private static (A2uiCatalog Catalog, A2uiGenerator Generator) CreateV10BasicGenerator(ILoggerFactory? loggerFactory = null)
    {
        var catalog = new BundledCatalogProvider(A2uiVersion.V10).Load();
        var config = new CatalogConfig(catalog, loggerFactory: loggerFactory);
        var generator = new A2uiGenerator([config], loggerFactory: loggerFactory);
        return (catalog, generator);
    }

    [Fact]
    public async Task UseA2ui_InjectsPromptSnippetAndParsesStreamedExpressDeltas()
    {
        var (_, generator) = CreateV10BasicGenerator();
        var fake = new FakeStreamingChatClient();
        fake.EnqueueTextReply("""
            Here is your summary:
            <a2ui>
            root = Column([title, body])
            title = Text("Hello A2UI")
            body = Text("Streamed progressively")
            </a2ui>
            All done!
            """, chunkSize: 18);

        var client = fake.AsBuilder()
            .UseA2ui(generator, opts =>
            {
                opts.DefaultSurfaceId = "surf-1";
                opts.EmitRawTextDeltas = true;
            })
            .Build();

        var inputMessages = new List<ChatMessage>
        {
            new(ChatRole.System, "You are a helpful UI assistant."),
            new(ChatRole.User, "Show a greeting card"),
        };

        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in client.GetStreamingResponseAsync(inputMessages))
        {
            updates.Add(update);
        }

        // Caller's message list is never mutated
        inputMessages.Should().HaveCount(2);
        inputMessages[0].Text.Should().Be("You are a helpful UI assistant.");

        // Outgoing system prompt combines caller system message + Express prompt snippet
        fake.RecordedCalls.Should().HaveCount(1);
        var sentSystem = fake.RecordedCalls[0].Messages[0];
        sentSystem.Role.Should().Be(ChatRole.System);
        sentSystem.Text.Should().StartWith("You are a helpful UI assistant.");
        sentSystem.Text.Should().Contain("Column");
        sentSystem.Text.Should().Contain("Text");

        // Progressive A2uiMessagesContent deltas + surrounding text + raw deltas
        var a2uiContents = updates.SelectMany(u => u.Contents.OfType<A2uiMessagesContent>()).ToList();
        a2uiContents.Should().HaveCountGreaterThanOrEqualTo(2);
        a2uiContents.Should().OnlyContain(c => c.SurfaceId == "surf-1" && c.Format == A2uiInferenceFormat.Express);

        var plainText = string.Concat(updates.Select(u => u.Text));
        plainText.Should().Contain("Here is your summary:");
        plainText.Should().Contain("All done!");
        plainText.Should().NotContain("<a2ui>");

        updates.SelectMany(u => u.Contents.OfType<A2uiRawDeltaContent>()).Should().NotBeEmpty();

        var result = updates.Last().GetA2uiResult();
        result.Should().NotBeNull();
        result!.Succeeded.Should().BeTrue();
        result.SurfaceId.Should().Be("surf-1");
        result.Format.Should().Be(A2uiInferenceFormat.Express);
        result.Attempts.Should().Be(1);
        result.RetryCount.Should().Be(0);
        result.UsedFallback.Should().BeFalse();
        result.Messages.Should().NotBeEmpty();
        result.FirstTokenMs.Should().NotBeNull();
    }

    [Fact]
    public async Task GetResponseAsync_NonStreaming_AttachesResultAndMessages()
    {
        var (catalog, generator) = CreateV10BasicGenerator();
        var fake = new FakeStreamingChatClient();
        fake.EnqueueTextReply($$"""
            <a2ui-json>
            [
              {
                "version": "1.0",
                "createSurface": {
                  "surfaceId": "json-1",
                  "catalogId": "{{catalog.CatalogId}}"
                }
              },
              {
                "version": "1.0",
                "updateComponents": {
                  "surfaceId": "json-1",
                  "components": [
                    { "id": "root", "component": "Text", "text": "Direct JSON works" }
                  ]
                }
              }
            ]
            </a2ui-json>
            """, chunkSize: 30);

        var client = fake.AsBuilder()
            .UseA2ui(generator)
            .Build();

        var chatOptions = new ChatOptions
        {
            Instructions = "Keep it concise.",
        }.WithA2ui(req =>
        {
            req.SurfaceId = "json-1";
            req.Format = A2uiInferenceFormat.DirectJson;
        });

        var response = await client.GetResponseAsync(
            [new ChatMessage(ChatRole.User, "Say hello")],
            chatOptions);

        // Request options stripped before forwarding to inner client, Instructions folded into system message
        fake.RecordedCalls[0].Options!.AdditionalProperties!.ContainsKey(A2uiChatProperties.RequestOptionsKey)
            .Should().BeFalse();
        fake.RecordedCalls[0].Options!.Instructions.Should().BeNull();
        fake.RecordedCalls[0].Messages[0].Role.Should().Be(ChatRole.System);
        fake.RecordedCalls[0].Messages[0].Text.Should().Contain("Keep it concise.");

        var result = response.GetA2uiResult();
        result.Should().NotBeNull();
        result!.Succeeded.Should().BeTrue();
        result.Format.Should().Be(A2uiInferenceFormat.DirectJson);
        response.GetA2uiMessages().Should().NotBeEmpty();
    }

    [Fact]
    public async Task CompileError_RetriesWithDiagnosticsAndSucceeds()
    {
        var (_, generator) = CreateV10BasicGenerator();
        var fake = new FakeStreamingChatClient();
        fake.EnqueueTextReply("<a2ui>\nroot = UnknownWidget(\"bad\")\n</a2ui>");
        fake.EnqueueTextReply("<a2ui>\nroot = Text(\"Recovered\")\n</a2ui>");

        var client = fake.AsBuilder()
            .UseA2ui(generator, opts => opts.MaxCompileRetries = 1)
            .Build();

        var lifecycleStages = new List<A2uiLifecycleContent>();
        A2uiChatResult? finalResult = null;

        await foreach (var update in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Build text")]))
        {
            lifecycleStages.AddRange(update.Contents.OfType<A2uiLifecycleContent>());
            if (update.GetA2uiResult() is { } r)
            {
                finalResult = r;
            }
        }

        fake.RecordedCalls.Should().HaveCount(2);
        fake.RecordedCalls[1].Messages.Last().Role.Should().Be(ChatRole.User);
        fake.RecordedCalls[1].Messages.Last().Text.Should().Contain("UnknownWidget");
        fake.RecordedCalls[1].Messages.Last().Text.Should().Contain("<a2ui>");

        lifecycleStages.Should().Contain(l =>
            l.Stage == A2uiLifecycleStage.ValidationFailed &&
            l.WillRetry &&
            l.Format == A2uiInferenceFormat.Express);

        finalResult.Should().NotBeNull();
        finalResult!.Succeeded.Should().BeTrue();
        finalResult.Attempts.Should().Be(2);
        finalResult.RetryCount.Should().Be(1);
        finalResult.UsedFallback.Should().BeFalse();
        finalResult.Format.Should().Be(A2uiInferenceFormat.Express);
    }

    [Fact]
    public async Task ExpressFailsAllRetries_FallsBackToDirectJsonAndSucceeds()
    {
        var (catalog, generator) = CreateV10BasicGenerator();
        var fake = new FakeStreamingChatClient();
        fake.EnqueueTextReply("<a2ui>\nroot = BadWidgetOne()\n</a2ui>");
        fake.EnqueueTextReply("<a2ui>\nroot = BadWidgetTwo()\n</a2ui>");
        fake.EnqueueTextReply($$"""
            <a2ui-json>
            [
              {
                "version": "1.0",
                "createSurface": {
                  "surfaceId": "fb-1",
                  "catalogId": "{{catalog.CatalogId}}"
                }
              },
              {
                "version": "1.0",
                "updateComponents": {
                  "surfaceId": "fb-1",
                  "components": [
                    { "id": "root", "component": "Text", "text": "Fallback OK" }
                  ]
                }
              }
            ]
            </a2ui-json>
            """);

        var seenFormatsInTransformer = new List<A2uiInferenceFormat>();
        var client = fake.AsBuilder()
            .UseA2ui(generator, opts =>
            {
                opts.DefaultSurfaceId = "fb-1";
                opts.MaxCompileRetries = 1;
                opts.EnableExpressToDirectJsonFallback = true;
                opts.AttemptMessagesTransformer = (msgs, ctx) =>
                {
                    seenFormatsInTransformer.Add(ctx.Format);
                    return msgs;
                };
            })
            .Build();

        var lifecycle = new List<A2uiLifecycleContent>();
        A2uiChatResult? finalResult = null;
        await foreach (var update in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Make UI")]))
        {
            lifecycle.AddRange(update.Contents.OfType<A2uiLifecycleContent>());
            if (update.GetA2uiResult() is { } r)
            {
                finalResult = r;
            }
        }

        fake.RecordedCalls.Should().HaveCount(3);
        seenFormatsInTransformer.Should().Equal(A2uiInferenceFormat.Express, A2uiInferenceFormat.DirectJson);
        lifecycle.Should().Contain(l => l.Stage == A2uiLifecycleStage.FallbackToDirectJson && l.WillRetry);

        finalResult.Should().NotBeNull();
        finalResult!.Succeeded.Should().BeTrue();
        finalResult.RequestedFormat.Should().Be(A2uiInferenceFormat.Express);
        finalResult.Format.Should().Be(A2uiInferenceFormat.DirectJson);
        finalResult.UsedFallback.Should().BeTrue();
        finalResult.Attempts.Should().Be(3);
        finalResult.RetryCount.Should().Be(1);
    }

    [Fact]
    public async Task ExpressFails_WhenFallbackDisabled_ReturnsFailedResult()
    {
        var (_, generator) = CreateV10BasicGenerator();
        var fake = new FakeStreamingChatClient();
        fake.EnqueueTextReply("<a2ui>\nroot = InvalidWidget()\n</a2ui>");

        var client = fake.AsBuilder()
            .UseA2ui(generator, opts =>
            {
                opts.MaxCompileRetries = 0;
                opts.EnableExpressToDirectJsonFallback = false;
            })
            .Build();

        var response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, "Fail")]);
        var result = response.GetA2uiResult();

        fake.RecordedCalls.Should().HaveCount(1);
        result.Should().NotBeNull();
        result!.Succeeded.Should().BeFalse();
        result.UsedFallback.Should().BeFalse();
        result.Attempts.Should().Be(1);
        result.ErrorMessage.Should().Contain("InvalidWidget");
    }

    [Fact]
    public async Task EmptyA2uiReply_RespectsRequireComponentsOption()
    {
        var (_, generator) = CreateV10BasicGenerator();
        var fake = new FakeStreamingChatClient();
        fake.EnqueueTextReply("Just a conversational reply with no UI.");

        var client = fake.AsBuilder()
            .UseA2ui(generator, opts =>
            {
                opts.RequireComponents = false;
                opts.MaxCompileRetries = 0;
            })
            .Build();

        var response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, "Hi")]);
        var result = response.GetA2uiResult();

        result.Should().NotBeNull();
        result!.Succeeded.Should().BeTrue();
        result.Messages.Should().BeEmpty();
        response.Text.Should().Be("Just a conversational reply with no UI.");
    }

    [Fact]
    public async Task ToolCallOnlyTurn_PassesThroughWithoutCompileRetry()
    {
        var (_, generator) = CreateV10BasicGenerator();
        var fake = new FakeStreamingChatClient();
        fake.EnqueueHandler((_, _, _) => EmitToolCall());

        static async IAsyncEnumerable<ChatResponseUpdate> EmitToolCall()
        {
            await Task.Yield();
            yield return new ChatResponseUpdate
            {
                Role = ChatRole.Assistant,
                Contents = [new FunctionCallContent("call-1", "get_weather", new Dictionary<string, object?> { ["city"] = "Sydney" })],
            };
        }

        var client = fake.AsBuilder()
            .UseA2ui(generator, opts => opts.MaxCompileRetries = 2)
            .Build();

        var response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, "Weather?")]);

        fake.RecordedCalls.Should().HaveCount(1);
        response.Messages.SelectMany(m => m.Contents.OfType<FunctionCallContent>())
            .Should().ContainSingle(fc => fc.Name == "get_weather" && fc.CallId == "call-1");
    }

    [Fact]
    public async Task Cancellation_MidStream_PropagatesOperationCanceledAndDisposesCleanly()
    {
        var (_, generator) = CreateV10BasicGenerator();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var innerCancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var fake = new FakeStreamingChatClient();
        fake.EnqueueHandler((_, _, ct) => HangingStream(ct));

        async IAsyncEnumerable<ChatResponseUpdate> HangingStream([EnumeratorCancellation] CancellationToken ct)
        {
            started.TrySetResult();
            yield return new ChatResponseUpdate(ChatRole.Assistant, "<a2ui>\nroot = Text(\"partial\")\n");
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), ct);
            }
            catch (OperationCanceledException)
            {
                innerCancelled.TrySetResult();
                throw;
            }
        }

        var client = fake.AsBuilder()
            .UseA2ui(generator)
            .Build();

        using var cts = new CancellationTokenSource();
        var streamTask = Task.Run(async () =>
        {
            await foreach (var _ in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Wait")], cancellationToken: cts.Token))
            {
            }
        });

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cts.Cancel();

        await innerCancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var act = async () => await streamTask.WaitAsync(TimeSpan.FromSeconds(5));
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Diagnostics_EmitsA2uiAgentSdkActivitiesMetricsAndLogs()
    {
        using var rootActivity = new Activity("a2ui-chat-diagnostics-test").Start();
        var traceId = rootActivity.TraceId;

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

        var longMetrics = new ConcurrentQueue<(string Name, long Value, Dictionary<string, object?> Tags)>();
        var doubleMetrics = new ConcurrentQueue<(string Name, double Value, Dictionary<string, object?> Tags)>();
        using var meterListener = new MeterListener();
        meterListener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == A2uiDiagnostics.MeterName)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        meterListener.SetMeasurementEventCallback<long>((inst, value, tags, _) =>
        {
            if (Activity.Current?.TraceId != traceId) return;
            var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var tag in tags) dict[tag.Key] = tag.Value;
            longMetrics.Enqueue((inst.Name, value, dict));
        });
        meterListener.SetMeasurementEventCallback<double>((inst, value, tags, _) =>
        {
            if (Activity.Current?.TraceId != traceId) return;
            var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var tag in tags) dict[tag.Key] = tag.Value;
            doubleMetrics.Enqueue((inst.Name, value, dict));
        });
        meterListener.Start();

        using var loggerFactory = new RecordingLoggerFactory();
        var (catalog, generator) = CreateV10BasicGenerator(loggerFactory);
        var fake = new FakeStreamingChatClient();
        // Attempt 1 fails Express, Attempt 2 fails Express -> falls back to DirectJson and succeeds
        fake.EnqueueTextReply("<a2ui>\nroot = NopeA()\n</a2ui>");
        fake.EnqueueTextReply("<a2ui>\nroot = NopeB()\n</a2ui>");
        fake.EnqueueTextReply($$"""
            <a2ui-json>
            [
              { "version": "1.0", "createSurface": { "surfaceId": "diag-chat", "catalogId": "{{catalog.CatalogId}}" } },
              { "version": "1.0", "updateComponents": { "surfaceId": "diag-chat", "components": [{ "id": "root", "component": "Text", "text": "OK" }] } }
            ]
            </a2ui-json>
            """);

        var services = new ServiceCollection();
        services.AddSingleton(generator);
        services.AddSingleton<ILoggerFactory>(loggerFactory);
        using var sp = services.BuildServiceProvider();

        var client = fake.AsBuilder()
            .UseA2ui(opts => opts.DefaultSurfaceId = "diag-chat")
            .Build(sp);

        var response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, "Test diagnostics")]);
        response.GetA2uiResult()!.Succeeded.Should().BeTrue();

        var activityNames = activities.Select(a => a.OperationName).ToList();
        activityNames.Should().Contain("a2ui.chat");
        activityNames.Should().Contain("a2ui.processor.create");
        activityNames.Should().Contain("a2ui.stream");
        activityNames.Should().Contain("a2ui.parse");

        var chatSpan = activities.First(a => a.OperationName == "a2ui.chat");
        chatSpan.GetTagItem("a2ui.surface_id").Should().Be("diag-chat");
        chatSpan.GetTagItem("a2ui.format").Should().Be("direct_json");
        chatSpan.GetTagItem("a2ui.attempts").Should().Be(3);
        chatSpan.GetTagItem("a2ui.retries").Should().Be(1);
        chatSpan.GetTagItem("a2ui.fallback").Should().Be(true);
        chatSpan.GetTagItem("a2ui.result").Should().Be("ok");

        longMetrics.Should().Contain(m => m.Name == "a2ui.chat.requests" && Equals(m.Tags["a2ui.result"], "ok"));
        longMetrics.Should().Contain(m => m.Name == "a2ui.chat.retries" && m.Value == 1);
        longMetrics.Should().Contain(m => m.Name == "a2ui.chat.fallbacks" && m.Value == 1);
        doubleMetrics.Should().Contain(m => m.Name == "a2ui.chat.duration");

        var logIds = loggerFactory.Entries.Select(e => e.EventId.Id).ToList();
        logIds.Should().Contain([2001, 2002, 2003, 2004]);
    }

    [Fact]
    public async Task MessagePostProcessor_TransformsMessagesWhilePreservingRawMessages()
    {
        var (_, generator) = CreateV10BasicGenerator();
        var fake = new FakeStreamingChatClient();
        fake.EnqueueTextReply("<a2ui>\nroot = Text(\"Original\")\n</a2ui>");

        var client = fake.AsBuilder()
            .UseA2ui(generator, opts =>
            {
                opts.DefaultSurfaceId = "post-1";
                opts.MessagePostProcessor = (messages, ctx) =>
                {
                    ctx.SurfaceId.Should().Be("post-1");
                    return messages.Select(m =>
                    {
                        var clone = (JsonObject)m.DeepClone();
                        clone["x-post-processed"] = true;
                        return clone;
                    }).ToList();
                };
            })
            .Build();

        var emittedContents = new List<A2uiMessagesContent>();
        A2uiChatResult? finalResult = null;
        await foreach (var update in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Hello")]))
        {
            emittedContents.AddRange(update.Contents.OfType<A2uiMessagesContent>());
            if (update.GetA2uiResult() is { } result)
            {
                finalResult = result;
            }
        }

        emittedContents.Should().NotBeEmpty();
        emittedContents.SelectMany(c => c.Messages)
            .Should().OnlyContain(m => m["x-post-processed"] != null && m["x-post-processed"]!.GetValue<bool>());
        emittedContents.SelectMany(c => c.RawMessages)
            .Should().OnlyContain(m => m["x-post-processed"] == null);

        finalResult.Should().NotBeNull();
        finalResult!.Messages.Should().OnlyContain(m => m["x-post-processed"] != null);
    }

    [Fact]
    public async Task DirectJsonOffsetError_IncludesLocationSnippetInRetryPrompt_AndRecordsFallbackReason()
    {
        using var rootActivity = new Activity("a2ui-fallback-retry-test").Start();
        var traceId = rootActivity.TraceId;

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

        var (catalog, generator) = CreateV10BasicGenerator();
        var fake = new FakeStreamingChatClient();

        // Attempt 1 & 2: Express fails -> fallback to DirectJson.
        fake.EnqueueTextReply("<a2ui>\nroot = UnknownExpressWidget()\n</a2ui>");
        fake.EnqueueTextReply("<a2ui>\nroot = AnotherBadWidget()\n</a2ui>");

        // Attempt 3 (DirectJson): missing comma between array items triggers "Invalid JSON at <pos>: expected ',' or ']'".
        fake.EnqueueTextReply($$"""
            <a2ui-json>
            [
              { "version": "1.0", "createSurface": { "surfaceId": "fb-retry", "catalogId": "{{catalog.CatalogId}}" } }
              { "version": "1.0", "updateComponents": { "surfaceId": "fb-retry", "components": [{ "id": "root", "component": "Text", "text": "Broken" }] } }
            ]
            </a2ui-json>
            """);

        // Attempt 4 (DirectJson retry): corrected JSON succeeds.
        fake.EnqueueTextReply($$"""
            <a2ui-json>
            [
              { "version": "1.0", "createSurface": { "surfaceId": "fb-retry", "catalogId": "{{catalog.CatalogId}}" } },
              { "version": "1.0", "updateComponents": { "surfaceId": "fb-retry", "components": [{ "id": "root", "component": "Text", "text": "Recovered JSON" }] } }
            ]
            </a2ui-json>
            """);

        var client = fake.AsBuilder()
            .UseA2ui(generator, opts =>
            {
                opts.DefaultSurfaceId = "fb-retry";
                opts.MaxCompileRetries = 1;
                opts.EnableExpressToDirectJsonFallback = true;
            })
            .Build();

        var response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, "Render text")]);
        var result = response.GetA2uiResult();

        result.Should().NotBeNull();
        result!.Succeeded.Should().BeTrue();
        result.UsedFallback.Should().BeTrue();
        result.Attempts.Should().Be(4);

        // Retry prompt sent on attempt 4 should contain exact line/column & snippet marker instead of bare offset.
        var retryUserMsg = fake.RecordedCalls[3].Messages.Last().Text!;
        retryUserMsg.Should().Contain("Invalid JSON at");
        retryUserMsg.Should().Contain("Location: line");
        retryUserMsg.Should().Contain("column");
        retryUserMsg.Should().Contain("<-- [ERROR HERE]");

        var chatSpan = activities.First(a => a.OperationName == "a2ui.chat");
        chatSpan.GetTagItem("a2ui.fallback").Should().Be(true);
        chatSpan.GetTagItem("a2ui.fallback_reason")?.ToString().Should().Contain("AnotherBadWidget");
    }

    [Fact]
    public async Task Streaming_ForwardsTextReasoningContentWithoutPollutingSurfaceParsing()
    {
        var (_, generator) = CreateV10BasicGenerator();
        var fake = new FakeStreamingChatClient();
        fake.EnqueueHandler((_, _, ct) =>
        {
            return StreamReasoningAndUi(ct);

            static async IAsyncEnumerable<ChatResponseUpdate> StreamReasoningAndUi(
                [EnumeratorCancellation] CancellationToken token)
            {
                yield return new ChatResponseUpdate(ChatRole.Assistant, [new TextReasoningContent("Thinking through structure...")]);
                await Task.Yield();
                token.ThrowIfCancellationRequested();
                yield return new ChatResponseUpdate(ChatRole.Assistant, "<a2ui>\nroot = Text(\"Ready\")\n</a2ui>");
            }
        });

        var client = fake.AsBuilder()
            .UseA2ui(generator, opts => opts.DefaultSurfaceId = "reason-pass")
            .Build();

        var seenReasoning = new List<string>();
        A2uiChatResult? finalResult = null;
        await foreach (var update in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "Build card")]))
        {
            foreach (var tr in update.Contents.OfType<TextReasoningContent>())
            {
                if (!string.IsNullOrEmpty(tr.Text))
                {
                    seenReasoning.Add(tr.Text);
                }
            }

            if (update.GetA2uiResult() is { } result)
            {
                finalResult = result;
            }
        }

        seenReasoning.Should().Equal(["Thinking through structure..."]);
        finalResult.Should().NotBeNull();
        finalResult!.Succeeded.Should().BeTrue();
        finalResult.Messages.Should().ContainSingle();
    }
}
