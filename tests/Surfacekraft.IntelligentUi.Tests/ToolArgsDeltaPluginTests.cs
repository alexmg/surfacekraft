using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Surfacekraft.Abstractions;

namespace Surfacekraft.IntelligentUi.Tests;

public sealed class ToolArgsDeltaPluginTests
{
    private sealed record FakeVendorStart(int Index, string CallId, string Name);
    private sealed record FakeVendorDelta(int Index, string Fragment);
    private sealed record FakeVendorStop(int Index);
    private sealed record FakeStatelessDelta(string CallId, string Name, string Fragment, bool Done);

    [Fact]
    public void ToolArgsDeltaExtractorBuilder_SupportsStatelessAndStatefulAotSafePlugins()
    {
        var services = new ServiceCollection();
        services.AddSurfacekraftToolArgsDeltaExtractor<FakeStatelessDelta>(
            raw => new ToolArgsDeltaContent(raw.CallId, raw.Name, raw.Fragment, raw.Done));
        services.AddSurfacekraftToolArgsDeltaExtractor(
            ToolArgsDeltaExtractorBuilder
                .CreateState<Dictionary<int, (string CallId, string Name)>>()
                .On<FakeVendorStart>((state, ev) =>
                {
                    state[ev.Index] = (ev.CallId, ev.Name);
                    return new ToolArgsDeltaContent(ev.CallId, ev.Name, argumentsDelta: null, isCompleted: false);
                })
                .On<FakeVendorDelta>((state, ev) =>
                    state.TryGetValue(ev.Index, out var meta)
                        ? new ToolArgsDeltaContent(meta.CallId, meta.Name, ev.Fragment, isCompleted: false)
                        : null)
                .On<FakeVendorStop>((state, ev) =>
                    state.TryGetValue(ev.Index, out var meta)
                        ? new ToolArgsDeltaContent(meta.CallId, meta.Name, argumentsDelta: null, isCompleted: true)
                        : null)
                .BuildFactory());

        var provider = services.BuildServiceProvider();
        var factories = provider.GetServices<IToolArgsDeltaExtractorFactory>().ToList();
        factories.Should().HaveCount(2);

        var composite = CompositeToolArgsDeltaExtractor.FromFactories(factories);

        // 1. Direct pass-through content wins without needing RawRepresentation
        var direct = composite.Extract(new ChatResponseUpdate(ChatRole.Assistant,
            [new ToolArgsDeltaContent("direct-1", "my_tool", "{\"a\":1}", isCompleted: false)])).ToList();
        direct.Should().ContainSingle();
        direct[0].CallId.Should().Be("direct-1");

        // 2. Stateless plugin
        var stateless = composite.Extract(new ChatResponseUpdate
        {
            RawRepresentation = new FakeStatelessDelta("s-1", "generateSandboxedUi", "{\"html\":\"<p>ok</p>\"}", true),
        }).ToList();
        stateless.Should().ContainSingle();
        stateless[0].CallId.Should().Be("s-1");
        stateless[0].IsCompleted.Should().BeTrue();

        // 3. Stateful multi-frame plugin
        var f1 = composite.Extract(new ChatResponseUpdate { RawRepresentation = new FakeVendorStart(0, "v-1", "generateSandboxedUi") }).ToList();
        var f2 = composite.Extract(new ChatResponseUpdate { RawRepresentation = new FakeVendorDelta(0, "{\"html\":\"<div") }).ToList();
        var f3 = composite.Extract(new ChatResponseUpdate { RawRepresentation = new FakeVendorStop(0) }).ToList();

        f1.Should().ContainSingle().Which.ToolName.Should().Be("generateSandboxedUi");
        f2.Should().ContainSingle().Which.ArgumentsDelta.Should().Be("{\"html\":\"<div");
        f3.Should().ContainSingle().Which.IsCompleted.Should().BeTrue();
    }

    [Fact]
    public void JsonElementToolArgsDeltaExtractor_ExtractsAnthropicBedrockGeminiAndOpenAiShapes()
    {
        // Anthropic Messages SSE: content_block_start -> input_json_delta -> content_block_stop
        var anthropic = new JsonElementToolArgsDeltaExtractor();
        var a1 = ExtractJson(anthropic, """{"type":"content_block_start","index":1,"content_block":{"type":"tool_use","id":"toolu_1","name":"generateSandboxedUi"}}""");
        var a2 = ExtractJson(anthropic, """{"type":"content_block_delta","index":1,"delta":{"type":"input_json_delta","partial_json":"{\"html\":\"<p>Hi</p>\"}"}}""");
        var a3 = ExtractJson(anthropic, """{"type":"content_block_stop","index":1}""");

        a1.Should().ContainSingle().Which.ToolName.Should().Be("generateSandboxedUi");
        a2.Should().ContainSingle().Which.ArgumentsDelta.Should().Be("""{"html":"<p>Hi</p>"}""");
        a3.Should().ContainSingle().Which.IsCompleted.Should().BeTrue();

        // AWS Bedrock Converse Stream: contentBlockStart -> contentBlockDelta -> contentBlockStop
        var bedrock = new JsonElementToolArgsDeltaExtractor();
        var b1 = ExtractJson(bedrock, """{"contentBlockStart":{"contentBlockIndex":0,"start":{"toolUse":{"toolUseId":"br_1","name":"list_flags"}}}}""");
        var b2 = ExtractJson(bedrock, """{"contentBlockDelta":{"contentBlockIndex":0,"delta":{"toolUse":{"input":"{\"environment\":\"prod\"}"}}}}""");
        var b3 = ExtractJson(bedrock, """{"contentBlockStop":{"contentBlockIndex":0}}""");

        b1.Should().ContainSingle().Which.ToolName.Should().Be("list_flags");
        b2.Should().ContainSingle().Which.ArgumentsDelta.Should().Be("""{"environment":"prod"}""");
        b3.Should().ContainSingle().Which.IsCompleted.Should().BeTrue();

        // Google Gemini functionCall
        var gemini = new JsonElementToolArgsDeltaExtractor();
        var g1 = ExtractJson(gemini, """{"candidates":[{"content":{"parts":[{"functionCall":{"id":"gem_1","name":"list_flags","args":{"environment":"staging"}}}]}}]}""");
        g1.Should().ContainSingle();
        g1[0].CallId.Should().Be("gem_1");
        g1[0].ToolName.Should().Be("list_flags");
        g1[0].ArgumentsDelta.Should().Contain("staging");
        g1[0].IsCompleted.Should().BeTrue();

        // OpenAI Chat Completions raw JSON
        var openai = new JsonElementToolArgsDeltaExtractor();
        var o1 = ExtractJson(openai, """{"choices":[{"delta":{"tool_calls":[{"index":0,"id":"oa_1","function":{"name":"generateSandboxedUi","arguments":"{\"initialHeight\":320"}}]}}]}""");
        var o2 = ExtractJson(openai, """{"choices":[{"delta":{"tool_calls":[{"index":0,"function":{"arguments":",\"html\":\"<p>OK</p>\"}"}}]}}]}""");
        o1.Should().ContainSingle().Which.CallId.Should().Be("oa_1");
        o2.Should().ContainSingle().Which.CallId.Should().Be("oa_1");
        o2[0].ArgumentsDelta.Should().Contain("<p>OK</p>");
    }

    private static List<ToolArgsDeltaContent> ExtractJson(JsonElementToolArgsDeltaExtractor extractor, string json)
    {
        using var doc = JsonDocument.Parse(json);
        var update = new ChatResponseUpdate { RawRepresentation = doc.RootElement.Clone() };
        extractor.CanExtract(update).Should().BeTrue();
        return extractor.Extract(update).ToList();
    }
}
