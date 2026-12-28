using System.ClientModel.Primitives;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenAI.Chat;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.A2ui.Hosting.CopilotKit;
using Surfacekraft.IntelligentUi.Hosting.AgUi;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

namespace Surfacekraft.IntelligentUi.Tests;

public sealed class IntelligentUiWidgetAguiAgentIntegrationTests
{
    private sealed class FakeChatClient : IChatClient
    {
        private readonly Queue<Func<IReadOnlyList<ChatMessage>, ChatOptions?, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>>> _handlers = new();

        public List<IReadOnlyList<ChatMessage>> RecordedMessages { get; } = [];
        public List<ChatOptions?> RecordedOptions { get; } = [];

        public void Enqueue(
            Func<IReadOnlyList<ChatMessage>, ChatOptions?, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>> handler) =>
            _handlers.Enqueue(handler);

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();
            RecordedMessages.Add(list);
            RecordedOptions.Add(options);
            return _handlers.Dequeue()(list, options, cancellationToken);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    private static async Task<(WebApplication App, HttpClient Client)> CreateHostAsync(
        FakeChatClient fakeClient,
        Action<IntelligentUiWidgetAguiAgentOptions>? configureAgent = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddIntelligentUiHosting();
        builder.Services.AddSingleton<IChatClient>(fakeClient);
        builder.Services.AddSingleton(sp =>
        {
            var opts = new IntelligentUiWidgetAguiAgentOptions();
            configureAgent?.Invoke(opts);
            return new IntelligentUiWidgetAguiAgent(
                sp.GetRequiredService<IChatClient>(),
                opts,
                sp.GetRequiredService<ActiveRunRegistry>(),
                sp.GetRequiredService<ILoggerFactory>());
        });

        var app = builder.Build();
        app.UseAguiActivityMessageCompatibility("/api/copilotkit/agent/default/run");
        app.MapAGUIServer(
            "/api/copilotkit/agent/default/run",
            (HttpContext ctx) => ctx.RequestServices.GetRequiredService<IntelligentUiWidgetAguiAgent>());
        app.MapCopilotKitRuntimeEndpoints(rt =>
        {
            rt.IntelligentUiEnabled = true;
        });

        await app.StartAsync();
        return (app, app.GetTestClient());
    }

    private static async Task<List<JsonObject>> ParseSseEventsAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var raw = await response.Content.ReadAsStringAsync();
        var events = new List<JsonObject>();
        foreach (var line in raw.Split('\n'))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("data:", StringComparison.Ordinal)) continue;
            var json = trimmed["data:".Length..].Trim();
            if (json.Length == 0 || json == "[DONE]") continue;
            if (JsonNode.Parse(json) is JsonObject obj) events.Add(obj);
        }

        return events;
    }

    private static StreamingChatCompletionUpdate CreateChatChunk(string? callId, string? name, string argsFragment)
    {
        var toolCall = new JsonObject
        {
            ["index"] = 0,
            ["function"] = new JsonObject
            {
                ["arguments"] = argsFragment,
            },
        };
        if (callId is not null) toolCall["id"] = callId;
        if (name is not null)
        {
            toolCall["type"] = "function";
            toolCall["function"]!.AsObject()["name"] = name;
        }

        var root = new JsonObject
        {
            ["id"] = "chatcmpl-stream",
            ["object"] = "chat.completion.chunk",
            ["created"] = 1700000000,
            ["model"] = "gpt-4o",
            ["choices"] = new JsonArray
            {
                new JsonObject
                {
                    ["index"] = 0,
                    ["delta"] = new JsonObject
                    {
                        ["tool_calls"] = new JsonArray(toolCall),
                    },
                },
            },
        };

        return ModelReaderWriter.Read<StreamingChatCompletionUpdate>(BinaryData.FromString(root.ToJsonString()))!;
    }

    [Fact]
    public async Task LiveOpenAiDeltaStream_EmitsProgressiveIntelligentUiEventsAndDoesNotDuplicateOnFunctionCallContent()
    {
        var fake = new FakeChatClient();
        fake.Enqueue(StreamOpenAiToolCall);

        static async IAsyncEnumerable<ChatResponseUpdate> StreamOpenAiToolCall(
            IReadOnlyList<ChatMessage> _,
            ChatOptions? __,
            [EnumeratorCancellation] CancellationToken ct)
        {
            // Simulate Microsoft.Extensions.AI.OpenAI yielding raw StreamingChatCompletionUpdate chunks
            // followed by the materialized FunctionCallContent at the end of the stream.
            yield return new ChatResponseUpdate
            {
                Role = ChatRole.Assistant,
                RawRepresentation = CreateChatChunk("call_live_1", "generateSandboxedUi", "{\"initialHeight\":380,\"css\":\".c{color:teal}\",\"html\":\"<div class='c'>Part 1"),
            };
            await Task.Yield();

            yield return new ChatResponseUpdate
            {
                Role = ChatRole.Assistant,
                RawRepresentation = CreateChatChunk(null, null, " and Part 2</div>\",\"jsExpressions\":[\"init()\"]}"),
            };
            await Task.Yield();

            yield return new ChatResponseUpdate(ChatRole.Assistant, [
                new FunctionCallContent("call_live_1", "generateSandboxedUi", new Dictionary<string, object?>
                {
                    ["initialHeight"] = 380,
                    ["css"] = ".c{color:teal}",
                    ["html"] = "<div class='c'>Part 1 and Part 2</div>",
                    ["jsExpressions"] = new[] { "init()" },
                }),
            ]);
        }

        var (app, client) = await CreateHostAsync(fake);
        await using var _ = app;
        using var __ = client;

        // Verify /info advertises openGenerativeUIEnabled: true
        var infoResp = await client.GetAsync("/api/copilotkit/info");
        var infoJson = JsonNode.Parse(await infoResp.Content.ReadAsStringAsync())!.AsObject();
        infoJson["openGenerativeUIEnabled"]!.GetValue<bool>().Should().BeTrue();

        var runBody = new JsonObject
        {
            ["threadId"] = "iui-t1",
            ["runId"] = "iui-r1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Build a calculator" },
            },
            ["context"] = new JsonArray
            {
                new JsonObject
                {
                    ["description"] = "Design guidelines for the generateSandboxedUi tool.",
                    ["value"] = "Use darkroom palette.",
                },
                new JsonObject
                {
                    ["description"] = "Sandbox functions available in generated sandboxed UI code.",
                    ["value"] = "[{\"name\":\"sendPrompt\"}]",
                },
            },
        };

        var resp = await client.PostAsync(
            "/api/copilotkit/agent/default/run",
            new StringContent(runBody.ToJsonString(), Encoding.UTF8, "application/json"));
        var events = await ParseSseEventsAsync(resp);

        // Exactly one ACTIVITY_SNAPSHOT (no duplicate from trailing FunctionCallContent).
        var snapshots = events.Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT").ToList();
        snapshots.Should().ContainSingle();
        snapshots[0]["activityType"]!.GetValue<string>().Should().Be(IntelligentUiConstants.ActivityType);
        snapshots[0]["messageId"]!.GetValue<string>().Should().Be("call_live_1-activity");

        // ACTIVITY_SNAPSHOT must precede held TOOL_CALL_START.
        var snapshotIndex = events.FindIndex(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT");
        var toolStartIndex = events.FindIndex(e => e["type"]?.GetValue<string>() == "TOOL_CALL_START");
        snapshotIndex.Should().BeLessThan(toolStartIndex);

        // Incremental HTML chunks were emitted as two separate /html/- deltas.
        var htmlChunkDeltas = events
            .Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_DELTA")
            .SelectMany(e => e["patch"]!.AsArray())
            .Where(op => op!["path"]?.GetValue<string>() == "/html/-")
            .Select(op => op!["value"]!.GetValue<string>())
            .ToList();
        htmlChunkDeltas.Should().Equal("<div class='c'>Part 1", " and Part 2</div>");

        // Final /generating = false delta followed by TOOL_CALL_END.
        var generatingDoneIndex = events.FindLastIndex(e =>
            e["type"]?.GetValue<string>() == "ACTIVITY_DELTA" &&
            e["patch"]!.AsArray().Any(op => op!["path"]?.GetValue<string>() == "/generating"));
        var toolEndIndex = events.FindLastIndex(e => e["type"]?.GetValue<string>() == "TOOL_CALL_END");
        generatingDoneIndex.Should().BeGreaterThan(0);
        generatingDoneIndex.Should().BeLessThan(toolEndIndex);

        // Verify client context flowed into system prompt without duplicating default design guidelines.
        var systemText = fake.RecordedMessages[0][0].Text!;
        systemText.Should().Contain("Use darkroom palette.");
        systemText.Should().Contain("sendPrompt");
        systemText.Should().NotContain("## Design Guidelines");

        // Verify declaration-only generateSandboxedUi tool was attached.
        fake.RecordedOptions[0]!.Tools.Should().ContainSingle(t => t.Name == IntelligentUiConstants.ToolName);
        fake.RecordedOptions[0]!.Tools![0].Should().BeOfType<IntelligentUiToolDeclaration>();
    }

    [Fact]
    public async Task BufferedFallback_WithValidationRetry_RetriesOnSandboxViolationAndSucceeds()
    {
        var fake = new FakeChatClient();

        // Attempt 1: buffered FunctionCallContent violating IUI002 (localStorage)
        fake.Enqueue(BufferedInvalidCall);
        // Attempt 2: clean buffered FunctionCallContent
        fake.Enqueue(BufferedValidCall);

        static async IAsyncEnumerable<ChatResponseUpdate> BufferedInvalidCall(
            IReadOnlyList<ChatMessage> _,
            ChatOptions? __,
            [EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, [
                new FunctionCallContent("call_bad", "generateSandboxedUi", new Dictionary<string, object?>
                {
                    ["initialHeight"] = 300,
                    ["html"] = "<div>Bad</div>",
                    ["jsFunctions"] = "localStorage.setItem('a','b');",
                }),
            ]);
        }

        static async IAsyncEnumerable<ChatResponseUpdate> BufferedValidCall(
            IReadOnlyList<ChatMessage> _,
            ChatOptions? __,
            [EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, [
                new FunctionCallContent("call_good", "generateSandboxedUi", new Dictionary<string, object?>
                {
                    ["initialHeight"] = 320,
                    ["css"] = "div{font-weight:600}",
                    ["html"] = "<div>Clean</div>",
                }),
            ]);
        }

        var (app, client) = await CreateHostAsync(fake, opts =>
        {
            opts.MaxValidationRetries = 1;
            opts.EmitToolCallEvents = false;
        });
        await using var _ = app;
        using var __ = client;

        var runBody = new JsonObject
        {
            ["threadId"] = "iui-retry",
            ["runId"] = "iui-retry-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Make a widget" },
            },
        };

        var resp = await client.PostAsync(
            "/api/copilotkit/agent/default/run",
            new StringContent(runBody.ToJsonString(), Encoding.UTF8, "application/json"));
        var events = await ParseSseEventsAsync(resp);

        fake.RecordedMessages.Should().HaveCount(2);
        fake.RecordedMessages[1].Last().Text.Should().Contain("IUI002");

        var snapshot = events.Single(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT");
        snapshot["messageId"]!.GetValue<string>().Should().Be("call_good-activity");
        snapshot["content"]!["initialHeight"]!.GetValue<double>().Should().Be(320);

        events.Any(e => e["type"]?.GetValue<string>() == "TOOL_CALL_START").Should().BeFalse();
    }

    [Fact]
    public async Task MultiTurnHistory_WithPriorIntelligentUiActivity_SummarizesWidgetSafelyThroughMiddleware()
    {
        var fake = new FakeChatClient();
        fake.Enqueue(PlainTextReply);

        static async IAsyncEnumerable<ChatResponseUpdate> PlainTextReply(
            IReadOnlyList<ChatMessage> _,
            ChatOptions? __,
            [EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, "Here is the answer.");
        }

        var (app, client) = await CreateHostAsync(fake);
        await using var _ = app;
        using var __ = client;

        var runBody = new JsonObject
        {
            ["threadId"] = "iui-hist",
            ["runId"] = "iui-hist-2",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Plot sine wave" },
                new JsonObject
                {
                    ["id"] = "call_1-activity",
                    ["role"] = "activity",
                    ["activityType"] = IntelligentUiConstants.ActivityType,
                    ["content"] = new JsonObject
                    {
                        ["initialHeight"] = 480,
                        ["html"] = new JsonArray("<svg>SECRET_HUGE_HTML</svg>"),
                        ["generating"] = false,
                    },
                },
                new JsonObject { ["id"] = "u2", ["role"] = "user", ["content"] = "Explain the amplitude" },
            },
        };

        var resp = await client.PostAsync(
            "/api/copilotkit/agent/default/run",
            new StringContent(runBody.ToJsonString(), Encoding.UTF8, "application/json"));
        var events = await ParseSseEventsAsync(resp);

        events.Any(e => e["type"]?.GetValue<string>() == "TEXT_MESSAGE_CONTENT").Should().BeTrue();

        var sentConversation = string.Join("\n", fake.RecordedMessages[0].Select(m => m.Text));
        sentConversation.Should().Contain("[Rendered interactive widget]");
        sentConversation.Should().NotContain("SECRET_HUGE_HTML");
    }
}
