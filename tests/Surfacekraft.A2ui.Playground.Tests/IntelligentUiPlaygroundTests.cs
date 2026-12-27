using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.A2ui.Playground.Agent;
using Surfacekraft.A2ui.Playground.Configuration;
using Surfacekraft.IntelligentUi;

namespace Surfacekraft.A2ui.Playground.Tests;

public sealed class IntelligentUiPlaygroundTests
{
    private sealed class DualRailFakeChatClient : IChatClient
    {
        public int RouterCallCount { get; private set; }
        public string RouterReply { get; set; } =
            """{"mode":"open_generative_ui","visualization":"calculator","confidence":0.95,"guidance":"Include reset button."}""";

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            RouterCallCount++;
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, RouterReply)));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var hasGenerateUiTool = options?.Tools?.Any(t => t.Name == IntelligentUiConstants.ToolName) == true;
            return hasGenerateUiTool
                ? StreamIntelligentUi(cancellationToken)
                : StreamA2ui(cancellationToken);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }

        private static async IAsyncEnumerable<ChatResponseUpdate> StreamIntelligentUi(
            [EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, [
                new FunctionCallContent("call_pg_1", IntelligentUiConstants.ToolName, new Dictionary<string, object?>
                {
                    ["initialHeight"] = 360,
                    ["placeholderMessages"] = new[] { "Building calculator" },
                    ["css"] = ".calc{padding:12px}",
                    ["html"] = "<div class='calc'>Tip Calculator</div>",
                    ["jsFunctions"] = "function init(){}",
                    ["jsExpressions"] = new[] { "init()" },
                }),
            ]);
        }

        private static async IAsyncEnumerable<ChatResponseUpdate> StreamA2ui(
            [EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, "<a2ui>\nroot = Text(\"Playground A2UI\")\n</a2ui>");
        }
    }

    private sealed class IntelligentUiFactory(DualRailFakeChatClient fakeClient)
        : WebApplicationFactory<A2uiPlaygroundAgent>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IChatClient>();
                services.AddSingleton<IChatClient>(fakeClient);
                services.RemoveAll<PlaygroundOptions>();
                services.AddSingleton(new PlaygroundOptions
                {
                    CodeAnalyzer = new CodeAnalyzerOptions { Enabled = false },
                    McpAppsDemo = new McpAppsDemoOptions { Enabled = false },
                });
            });
        }
    }

    private static async Task<List<JsonObject>> PostAndReadSseAsync(HttpClient client, JsonObject body)
    {
        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"));
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var raw = await resp.Content.ReadAsStringAsync();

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

    [Fact]
    public async Task PlaygroundHost_InfoAndRails_SupportA2uiIntelligentUiAndAutoRouting()
    {
        var fake = new DualRailFakeChatClient();
        using var factory = new IntelligentUiFactory(fake);
        using var client = factory.CreateClient();

        // 1. /api/agui/info advertises both A2UI and Intelligent UI (wire flag openGenerativeUIEnabled)
        var infoResp = await client.GetAsync("/api/agui/info");
        infoResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var info = JsonNode.Parse(await infoResp.Content.ReadAsStringAsync())!.AsObject();
        info["a2uiEnabled"]!.GetValue<bool>().Should().BeTrue();
        info["openGenerativeUIEnabled"]!.GetValue<bool>().Should().BeTrue();

        // 2. Omitting rail stays on A2UI without invoking the classifier
        var defaultEvents = await PostAndReadSseAsync(client, new JsonObject
        {
            ["threadId"] = "pg-rail-1",
            ["runId"] = "pg-r1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Show summary" },
            },
        });
        fake.RouterCallCount.Should().Be(0);
        defaultEvents.Should().Contain(e =>
            e["type"]!.GetValue<string>() == "ACTIVITY_SNAPSHOT" &&
            e["activityType"]!.GetValue<string>() == A2uiSurfaceEnvelopeOptions.DefaultActivityType);

        // 3. rail="intelligent-ui" routes directly to IntelligentUiWidgetAguiAgent without invoking the classifier
        var widgetEvents = await PostAndReadSseAsync(client, new JsonObject
        {
            ["threadId"] = "pg-rail-2",
            ["runId"] = "pg-r2",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Build a tip calculator" },
            },
            ["forwardedProps"] = new JsonObject { ["rail"] = "intelligent-ui" },
        });
        fake.RouterCallCount.Should().Be(0);
        widgetEvents.Should().Contain(e =>
            e["type"]!.GetValue<string>() == "ACTIVITY_SNAPSHOT" &&
            e["activityType"]!.GetValue<string>() == IntelligentUiConstants.ActivityType);

        // 3b. Legacy wire alias rail="open-gen-ui" continues to route cleanly
        var legacyWidgetEvents = await PostAndReadSseAsync(client, new JsonObject
        {
            ["threadId"] = "pg-rail-2b",
            ["runId"] = "pg-r2b",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Build a tip calculator" },
            },
            ["forwardedProps"] = new JsonObject { ["rail"] = "open-gen-ui" },
        });
        fake.RouterCallCount.Should().Be(0);
        legacyWidgetEvents.Should().Contain(e =>
            e["type"]!.GetValue<string>() == "ACTIVITY_SNAPSHOT" &&
            e["activityType"]!.GetValue<string>() == IntelligentUiConstants.ActivityType);

        // 4. rail="auto" invokes ChatClientPresentationRouter and emits surfacekraft.routing event
        var autoEvents = await PostAndReadSseAsync(client, new JsonObject
        {
            ["threadId"] = "pg-rail-3",
            ["runId"] = "pg-r3",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "u1", ["role"] = "user", ["content"] = "Make an interactive bill splitter" },
            },
            ["forwardedProps"] = new JsonObject { ["rail"] = "auto" },
        });
        fake.RouterCallCount.Should().Be(1);
        autoEvents.Should().Contain(e =>
            e["type"]!.GetValue<string>() == "CUSTOM" &&
            e["name"]!.GetValue<string>() == IntelligentUiConstants.RoutingEventName &&
            e["value"]!["mode"]!.GetValue<string>() == "open_generative_ui");
        autoEvents.Should().Contain(e =>
            e["type"]!.GetValue<string>() == "ACTIVITY_SNAPSHOT" &&
            e["activityType"]!.GetValue<string>() == IntelligentUiConstants.ActivityType);
    }
}
