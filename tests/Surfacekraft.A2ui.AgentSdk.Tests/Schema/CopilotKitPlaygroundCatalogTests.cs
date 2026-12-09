using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.CatalogTransformers;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;
using AwesomeAssertions;

namespace Surfacekraft.A2ui.AgentSdk.Tests;

public sealed class CopilotKitPlaygroundCatalogTests
{
    private const string PlaygroundCatalogId = "https://surfacekraft.dev/a2ui/catalogs/playground/v1";

    private static readonly HashSet<string> ServerOnlyMacros = new(StringComparer.Ordinal)
    {
        "FlightCard",
        "ProductCard",
        "WeatherReport",
    };

    private static string GetInferenceCatalogPath() =>
        Path.Combine(
            Paths.GetPlaygroundRoot(),
            "src",
            "a2ui",
            "export",
            "inference-catalog.json");

    private static CatalogConfig LoadPrunedPlaygroundCatalogConfig()
    {
        var rawCatalog = new FileSystemCatalogProvider(GetInferenceCatalogPath()).Load();
        var allowedComponents = rawCatalog.Components.Keys
            .Where(name => !ServerOnlyMacros.Contains(name))
            .ToList();

        return new CatalogConfig(
            rawCatalog,
            transformers: [new ComponentPruningTransformer(allowedComponents)]);
    }

    private static JsonObject PlaygroundRendererCapabilities() => new()
    {
        ["1.0"] = new JsonObject
        {
            ["supportedCatalogIds"] = new JsonArray(PlaygroundCatalogId),
        },
    };

    [Fact]
    public void LoadsPlaygroundInferenceCatalog_AndPrunesServerOnlyMacros()
    {
        var config = LoadPrunedPlaygroundCatalogConfig();
        var transformed = config.TransformedCatalog;

        transformed.CatalogId.Should().Be(PlaygroundCatalogId);
        transformed.ProtocolVersion.Should().Be("1.0");
        transformed.Components.Count.Should().Be(122);
        transformed.Functions.Count.Should().Be(16);
        transformed.Components.Keys.Should().NotContain(ServerOnlyMacros);
        transformed.Components.Keys.Should().Contain(["Column", "Row", "Grid", "Heading", "Stat", "Chart", "GraphView", "WeatherCard", "Button"]);
    }

    [Fact]
    public void ExpressFormat_GeneratesPrompt_StreamsAndParsesPlaygroundSurface()
    {
        var config = LoadPrunedPlaygroundCatalogConfig();
        var generator = new A2uiGenerator([config]);
        var processor = generator.CreateProcessor(
            PlaygroundRendererCapabilities(),
            new ExpressFormatFactory(surfaceId: "surface-1"));

        var prompt = processor.PromptSnippet;
        prompt.Should().Contain("# A2UI Express DSL Output Contract");
        prompt.Should().Contain("• Heading(");
        prompt.Should().Contain("• Stat(");
        prompt.Should().Contain("• Chart(");
        prompt.Should().Contain("## Catalog Instructions");
        prompt.Should().NotContain("• FlightCard(");
        prompt.Should().NotContain("• ProductCard(");
        prompt.Should().NotContain("• WeatherReport(");

        var llmReply = """
            Here is the dashboard you asked for.

            <a2ui>
            title = Heading("Q4 Revenue Overview", subtitle="Revenue grew 12% on EMEA renewals")
            kpi1 = Stat("Revenue", "$4.2M", delta="+12%", trend="up")
            kpi2 = Stat("Net Retention", "118%", delta="+3%", trend="up")
            kpis = Grid([kpi1, kpi2], columns=2)
            cta = Button("Export Report", onClick=Event("export_report", {quarter: "Q4"}))
            root = Column([title, kpis, cta], gap="md")
            </a2ui>
            """;

        // Full parse
        var parsed = processor.ParseResponse(llmReply);
        parsed.OfType<TextPart>().Should().ContainSingle()
            .Which.Text.Should().Contain("Here is the dashboard");
        var a2uiMessages = parsed.OfType<A2uiPart>().SelectMany(p => p.A2ui).ToList();
        a2uiMessages.Should().NotBeEmpty();
        a2uiMessages.Should().Contain(m => m.ContainsKey("createSurface"));

        // Streaming parse with small chunks
        var stream = processor.OpenStream(wrapped: true, afterRejectedBlock: "continue");
        var streamedParts = new List<StreamPart>();
        for (var i = 0; i < llmReply.Length; i += 17)
        {
            var chunk = llmReply.Substring(i, Math.Min(17, llmReply.Length - i));
            streamedParts.AddRange(stream.Feed(chunk));
        }
        streamedParts.AddRange(stream.Close());

        streamedParts.OfType<ErrorPart>().Should().BeEmpty();
        var streamedMessages = streamedParts.OfType<A2uiPart>().SelectMany(p => p.A2ui).ToList();
        streamedMessages.Should().NotBeEmpty();
        var createSurface = streamedMessages.FirstOrDefault(m => m.ContainsKey("createSurface"));
        createSurface.Should().NotBeNull();
        createSurface!["createSurface"]?["surfaceId"]?.GetValue<string>().Should().Be("surface-1");
        createSurface["createSurface"]?["catalogId"]?.GetValue<string>().Should().Be(PlaygroundCatalogId);
    }

    [Fact]
    public void ExpressFormat_ReportsDiagnostics_OnInvalidExpress()
    {
        var config = LoadPrunedPlaygroundCatalogConfig();
        var generator = new A2uiGenerator([config]);
        var processor = generator.CreateProcessor(
            PlaygroundRendererCapabilities(),
            new ExpressFormatFactory(surfaceId: "surface-err"));

        var invalidReply = """
            <a2ui>
            root = NonExistentComponent("hello")
            </a2ui>
            """;

        var act = () => processor.ParseResponse(invalidReply);
        act.Should().Throw<A2uiError>()
            .WithMessage("*NonExistentComponent*");

        var stream = processor.OpenStream(wrapped: true, afterRejectedBlock: "continue");
        var parts = stream.Feed(invalidReply).Concat(stream.Close()).ToList();
        parts.OfType<ErrorPart>().Should().NotBeEmpty();
    }

    [Fact]
    public void DirectJsonFormat_GeneratesPrompt_StreamsAndParsesPlaygroundSurface()
    {
        var config = LoadPrunedPlaygroundCatalogConfig();
        var generator = new A2uiGenerator([config]);
        var processor = generator.CreateProcessor(
            PlaygroundRendererCapabilities(),
            new DirectJsonFormatFactory());

        var prompt = processor.PromptSnippet;
        prompt.Should().Contain("<a2ui-json>");
        prompt.Should().Contain("Heading");
        prompt.Should().Contain("Stat");
        prompt.Should().NotContain("\"FlightCard\"");

        var llmReply = $$"""
            Summary below.

            <a2ui-json>
            [
              {
                "version": "1.0",
                "createSurface": {
                  "surfaceId": "surface-json-1",
                  "catalogId": "{{PlaygroundCatalogId}}"
                }
              },
              {
                "version": "1.0",
                "updateComponents": {
                  "surfaceId": "surface-json-1",
                  "components": [
                    { "id": "title", "component": "Heading", "text": "System Health" },
                    { "id": "uptime", "component": "Stat", "label": "Uptime", "value": "99.98%" },
                    { "id": "root", "component": "Column", "children": ["title", "uptime"] }
                  ]
                }
              }
            ]
            </a2ui-json>
            """;

        var parsed = processor.ParseResponse(llmReply);
        parsed.OfType<TextPart>().Should().ContainSingle();
        var a2uiMessages = parsed.OfType<A2uiPart>().SelectMany(p => p.A2ui).ToList();
        a2uiMessages.Should().HaveCount(2);

        var stream = processor.OpenStream(wrapped: true, afterRejectedBlock: "continue");
        var streamedParts = new List<StreamPart>();
        for (var i = 0; i < llmReply.Length; i += 23)
        {
            var chunk = llmReply.Substring(i, Math.Min(23, llmReply.Length - i));
            streamedParts.AddRange(stream.Feed(chunk));
        }
        streamedParts.AddRange(stream.Close());

        streamedParts.OfType<ErrorPart>().Should().BeEmpty();
        streamedParts.OfType<A2uiPart>().SelectMany(p => p.A2ui).Should().NotBeEmpty();
    }

    [Fact]
    public void ExpressDecompiler_RoundTripsPlaygroundV10Operations()
    {
        var config = LoadPrunedPlaygroundCatalogConfig();
        var catalog = config.TransformedCatalog;
        var decompiler = new ExpressDecompiler([catalog]);
        var generator = new A2uiGenerator([config]);
        var processor = generator.CreateProcessor(
            PlaygroundRendererCapabilities(),
            new ExpressFormatFactory(surfaceId: "surf-roundtrip"));

        var ops = new List<JsonObject>
        {
            new()
            {
                ["version"] = "1.0",
                ["createSurface"] = new JsonObject
                {
                    ["surfaceId"] = "surf-roundtrip",
                    ["catalogId"] = PlaygroundCatalogId,
                },
            },
            new()
            {
                ["version"] = "1.0",
                ["updateComponents"] = new JsonObject
                {
                    ["surfaceId"] = "surf-roundtrip",
                    ["components"] = new JsonArray
                    {
                        new JsonObject { ["id"] = "hdr", ["component"] = "Heading", ["text"] = "Tokyo Weather" },
                        new JsonObject
                        {
                            ["id"] = "wx",
                            ["component"] = "WeatherCard",
                            ["location"] = "Tokyo",
                            ["temp"] = 22,
                            ["condition"] = "Sunny",
                        },
                        new JsonObject
                        {
                            ["id"] = "root",
                            ["component"] = "Column",
                            ["children"] = new JsonArray("hdr", "wx"),
                        },
                    },
                },
            },
        };

        var express = decompiler.Decompile(ops, includeTags: false);
        express.Should().Contain("Heading(");
        express.Should().Contain("WeatherCard(");
        express.Should().Contain("root = Column(");

        // Re-compile the decompiled Express back into valid v1.0 A2UI messages
        var recompiled = processor.ParseResponse($"<a2ui>\n{express}\n</a2ui>");
        var recompiledMessages = recompiled.OfType<A2uiPart>().SelectMany(p => p.A2ui).ToList();
        recompiledMessages.Should().NotBeEmpty();
    }

    [Fact]
    public void GraphView_RoundTripsThroughExpressAndDirectJson()
    {
        var config = LoadPrunedPlaygroundCatalogConfig();
        var catalog = config.TransformedCatalog;
        var generator = new A2uiGenerator([config]);
        var expressProcessor = generator.CreateProcessor(
            PlaygroundRendererCapabilities(),
            new ExpressFormatFactory(surfaceId: "surf-graph"));
        var jsonProcessor = generator.CreateProcessor(
            PlaygroundRendererCapabilities(),
            new DirectJsonFormatFactory());
        var decompiler = new ExpressDecompiler([catalog]);

        expressProcessor.PromptSnippet.Should().Contain("• GraphView(");

        var expressReply = """
            <a2ui>
            root = GraphView(
              title="Order Pipeline",
              layout="layered",
              direction="LR",
              directed=true,
              highlight="bus",
              selectedNode=$/graph/selected,
              actionLabel="Inspect service",
              nodes=[
                {id: "api", label: "API Gateway", group: "Edge", shape: "pill"},
                {id: "bus", label: "Event Bus", group: "Infra", shape: "diamond", tone: "info"},
                {id: "billing", label: "Billing", group: "Workers", shape: "box"}
              ],
              edges=[
                {source: "api", target: "bus", label: "OrderPlaced", weight: 2},
                {source: "bus", target: "billing", label: "charge", style: "dashed"}
              ],
              onAction=Event("inspect_service", {nodeId: $/graph/selected})
            )
            </a2ui>
            """;

        var parsed = expressProcessor.ParseResponse(expressReply);
        var ops = parsed.OfType<A2uiPart>().SelectMany(p => p.A2ui).ToList();
        ops.Should().NotBeEmpty();

        var decompiled = decompiler.Decompile(ops, includeTags: false);
        decompiled.Should().Contain("GraphView(");
        decompiled.Should().Contain("Order Pipeline");
        decompiled.Should().Contain("Event(\"inspect_service\"");

        var recompiled = expressProcessor.ParseResponse($"<a2ui>\n{decompiled}\n</a2ui>");
        recompiled.OfType<A2uiPart>().SelectMany(p => p.A2ui).Should().NotBeEmpty();

        var jsonReply = $$"""
            <a2ui-json>
            [
              {
                "version": "1.0",
                "createSurface": {
                  "surfaceId": "surf-graph-json",
                  "catalogId": "{{PlaygroundCatalogId}}"
                }
              },
              {
                "version": "1.0",
                "updateComponents": {
                  "surfaceId": "surf-graph-json",
                  "components": [
                    {
                      "id": "root",
                      "component": "GraphView",
                      "title": "Order Pipeline",
                      "layout": "force",
                      "selectedNode": { "@path": "/graph/selected" },
                      "nodes": [
                        { "id": "api", "label": "API Gateway", "shape": "pill" },
                        { "id": "bus", "label": "Event Bus", "shape": "diamond" }
                      ],
                      "edges": [
                        { "source": "api", "target": "bus", "label": "OrderPlaced" }
                      ],
                      "onAction": {
                        "event": {
                          "name": "inspect_service",
                          "context": { "nodeId": { "@path": "/graph/selected" } }
                        }
                      }
                    }
                  ]
                }
              }
            ]
            </a2ui-json>
            """;

        var parsedJson = jsonProcessor.ParseResponse(jsonReply);
        parsedJson.OfType<A2uiPart>().SelectMany(p => p.A2ui).Should().HaveCount(2);
    }
}
