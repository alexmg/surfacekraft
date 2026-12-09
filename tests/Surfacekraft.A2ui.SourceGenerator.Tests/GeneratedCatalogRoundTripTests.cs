using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Builder;
using Surfacekraft.A2ui.AgentSdk.CatalogTransformers;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;
using AwesomeAssertions;

using BasicV09 = Surfacekraft.A2ui.SourceGenerator.Tests.Generated.BasicV09;
using BasicV10 = Surfacekraft.A2ui.SourceGenerator.Tests.Generated.BasicV10;
using Enterprise = Surfacekraft.A2ui.SourceGenerator.Tests.Generated.Enterprise;
using Mcp = Surfacekraft.A2ui.SourceGenerator.Tests.Generated.Mcp;
using Playground = Surfacekraft.A2ui.SourceGenerator.Tests.Generated.Playground;
using VegaChart = Surfacekraft.A2ui.SourceGenerator.Tests.Generated.VegaChart;

namespace Surfacekraft.A2ui.SourceGenerator.Tests;

public sealed class GeneratedCatalogRoundTripTests
{
    private static readonly HashSet<string> PlaygroundServerOnlyMacros = new(StringComparer.Ordinal)
    {
        "FlightCard",
        "ProductCard",
        "WeatherReport",
    };

    private static A2uiCatalog LoadBundledBasicCatalog(A2uiVersion version)
    {
        var config = Surfacekraft.A2ui.AgentSdk.BasicCatalog.BasicCatalog.GetConfig(version);
        var manager = new A2uiSchemaManager(version, [config]);
        return manager.GetSelectedCatalog();
    }

    private static CatalogConfig LoadPrunedPlaygroundCatalogConfig()
    {
        var path = Path.Combine(
            GeneratorTestHelper.FindRepoRoot(),
            "samples", "Surfacekraft.A2ui.Playground", "ClientApp",
            "src", "a2ui", "export", "inference-catalog.json");
        var rawCatalog = new FileSystemCatalogProvider(path).Load();
        var allowed = rawCatalog.Components.Keys
            .Where(name => !PlaygroundServerOnlyMacros.Contains(name))
            .ToList();
        return new CatalogConfig(rawCatalog, transformers: [new ComponentPruningTransformer(allowed)]);
    }

    private static A2uiCatalog LoadCatalogFromRepoPath(string relativePath, A2uiVersion version)
    {
        var fullPath = Path.Combine(GeneratorTestHelper.FindRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        var provider = new FileSystemCatalogProvider(fullPath);
        var config = new CatalogConfig("custom", provider);
        var manager = new A2uiSchemaManager(version, [config]);
        return manager.GetSelectedCatalog();
    }

    [Fact]
    public void BasicV09_GeneratedCatalog_ValidatesAndRoundTripsThroughExpressAndFromJson()
    {
        BasicV09.BasicV09Catalog.ProtocolVersion.Should().Be("0.9");
        BasicV09.BasicV09Catalog.ComponentNames.Should().HaveCount(18);

        var root = BasicV09.BasicV09Catalog.Column(
            BasicV09.BasicV09Catalog.Text(
                BasicV09.BasicV09Catalog.Literal("Order Summary"),
                variant: BasicV09.TextVariant.H2),
            BasicV09.BasicV09Catalog.Text(
                BasicV09.BasicV09Catalog.Path("/customer/name")),
            BasicV09.BasicV09Catalog.Text(
                BasicV09.BasicV09Catalog.Functions.FormatString("Total: ${/order/total}")),
            BasicV09.BasicV09Catalog.Row(
                BasicV09.BasicV09Catalog.Icon(BasicV09.IconName.ShoppingCart),
                BasicV09.BasicV09Catalog.Icon(new BasicV09.IconNameSvgPath("M12 2L2 22h20L12 2z")),
                BasicV09.BasicV09Catalog.Icon(BasicV09.BasicV09Catalog.Path("/status/icon"))),
            BasicV09.BasicV09Catalog.Tabs(
            [
                new BasicV09.TabsTabItem("Details", BasicV09.BasicV09Catalog.Text("Line items")),
                new BasicV09.TabsTabItem("Shipping", BasicV09.BasicV09Catalog.Text(BasicV09.BasicV09Catalog.Path("/shipping/eta"))),
            ]),
            BasicV09.BasicV09Catalog.TextField(
                label: "Promo code",
                value: BasicV09.BasicV09Catalog.Path("/checkout/promo"))
                .WithCheck(new Surfacekraft.A2ui.AgentSdk.Builder.V09.CheckRule(
                    BasicV09.BasicV09Catalog.Functions.Required(BasicV09.BasicV09Catalog.Path("/checkout/promo")),
                    "Promo code cannot be blank")),
            BasicV09.BasicV09Catalog.List(
                BasicV09.BasicV09Catalog.Each("/items", BasicV09.BasicV09Catalog.Text(BasicV09.BasicV09Catalog.Path("name")))),
            BasicV09.BasicV09Catalog.Button(
                child: BasicV09.BasicV09Catalog.Text("Submit"),
                action: BasicV09.BasicV09Catalog.Event("submit_order", new Dictionary<string, Surfacekraft.A2ui.AgentSdk.Builder.V09.DynamicValue>
                {
                    ["orderId"] = BasicV09.BasicV09Catalog.Path("/order/id"),
                }),
                variant: BasicV09.ButtonVariant.Primary))
            .WithId("root");

        var dataModel = new JsonObject
        {
            ["customer"] = new JsonObject { ["name"] = "Ada Lovelace" },
            ["order"] = new JsonObject { ["id"] = "ORD-42", ["total"] = "$99.00" },
        };

        var messages = BasicV09.BasicV09Catalog.BuildSurfaceMessages("order-surface", root, dataModel: dataModel);
        messages.Should().HaveCount(3); // createSurface + updateComponents + updateDataModel

        // Validate against bundled v0.9 Basic Catalog schema
        var catalog = LoadBundledBasicCatalog(A2uiVersion.V09);
        var validator = new A2uiValidator(catalog);
        var payload = new JsonArray([.. messages.Select(m => (JsonNode?)m.DeepClone())]);
        validator.Validate(payload);

        // Decompile through ExpressDecompiler
        var decompiler = new ExpressDecompiler([catalog], version: "0.9");
        var express = decompiler.Decompile(messages, includeTags: true);
        express.Should().Contain("<a2ui>");
        express.Should().Contain("Column(");
        express.Should().Contain("TextField(");
        express.Should().Contain("Button(");
        express.Should().Contain("Event(\"submit_order\"");

        // Re-parse Express back into validated A2UI messages
        var generator = new A2uiGenerator([Surfacekraft.A2ui.AgentSdk.BasicCatalog.BasicCatalog.GetConfig(A2uiVersion.V09)]);
        var capabilities = new JsonObject
        {
            ["v0.9"] = new JsonObject { ["supportedCatalogIds"] = new JsonArray(catalog.CatalogId) },
        };
        var processor = generator.CreateProcessor(capabilities, new ExpressFormatFactory(surfaceId: "order-surface"));
        var reparsed = processor.ParseResponse(express);
        var reparsedMessages = reparsed.OfType<A2uiPart>().SelectMany(p => p.A2ui).ToList();
        reparsedMessages.Should().Contain(m => m.ContainsKey("createSurface"));
        reparsedMessages.Should().Contain(m => m.ContainsKey("updateComponents"));

        // Deserialize components back via generated FromJson
        var updateComponents = messages.Single(m => m.ContainsKey("updateComponents"));
        var flatComponents = updateComponents["updateComponents"]!["components"]!.AsArray();
        var deserializedNodes = flatComponents
            .Select(c => BasicV09.BasicV09Catalog.FromJson(c!.AsObject()))
            .ToList();
        deserializedNodes.Should().ContainSingle(n => n is BasicV09.Column && n.Id == "root");
        deserializedNodes.Should().Contain(n => n is BasicV09.Button);
        deserializedNodes.Should().Contain(n => n is BasicV09.Tabs);
        deserializedNodes.Should().Contain(n => n is BasicV09.TextField);

        // Open-enum support on FromJson
        var openEnumJson = new JsonObject
        {
            ["id"] = "t-custom",
            ["component"] = "Text",
            ["text"] = "Hello",
            ["variant"] = "customDisplayVariant",
        };
        var openText = BasicV09.Text.FromJson(openEnumJson, BuilderValidationOptions.OpenEnums);
        openText.Variant.Should().NotBeNull();
        openText.Variant!.Value.Value.Should().Be("customDisplayVariant");
    }

    [Fact]
    public void BasicV10_GeneratedCatalog_ValidatesAndRoundTripsThroughExpressAndFromJson()
    {
        BasicV10.BasicV10Catalog.ProtocolVersion.Should().Be("1.0");
        BasicV10.BasicV10Catalog.ComponentNames.Should().HaveCount(18);

        var root = BasicV10.BasicV10Catalog.Column(
            BasicV10.BasicV10Catalog.Text(
                BasicV10.BasicV10Catalog.Literal("Settings"),
                variant: BasicV10.TextVariant.Body)
                .WithAccessibility(new Surfacekraft.A2ui.AgentSdk.Builder.V10.AccessibilityAttributes(label: "Settings heading")),
            BasicV10.BasicV10Catalog.Text(
                BasicV10.BasicV10Catalog.Functions.FormatString("Welcome, ${/user/name}")),
            BasicV10.BasicV10Catalog.ChoicePicker(
                options:
                [
                    new BasicV10.ChoicePickerOptionItem("Light", "light"),
                    new BasicV10.ChoicePickerOptionItem("Dark", "dark"),
                ],
                value: BasicV10.BasicV10Catalog.Path("/prefs/themes"),
                label: "Theme",
                variant: BasicV10.ChoicePickerVariant.MutuallyExclusive),
            BasicV10.BasicV10Catalog.TextField(
                label: "Display Name",
                value: BasicV10.BasicV10Catalog.Path("/user/name"))
                .WithCheck(new Surfacekraft.A2ui.AgentSdk.Builder.V10.CheckRule(
                    BasicV10.BasicV10Catalog.Functions.Required(BasicV10.BasicV10Catalog.Path("/user/name")),
                    "Display name is required")),
            BasicV10.BasicV10Catalog.Button(
                child: BasicV10.BasicV10Catalog.Text("Save"),
                action: BasicV10.BasicV10Catalog.Event("save_settings", new Dictionary<string, Surfacekraft.A2ui.AgentSdk.Builder.V10.DynamicValue>
                {
                    ["name"] = BasicV10.BasicV10Catalog.Path("/user/name"),
                }),
                variant: BasicV10.ButtonVariant.Primary))
            .WithId("root")
            .WithMetadataExtension("theme", "compact");

        var dataModel = new JsonObject
        {
            ["user"] = new JsonObject { ["name"] = "Grace Hopper" },
            ["prefs"] = new JsonObject { ["themes"] = new JsonArray("dark") },
        };

        var messages = BasicV10.BasicV10Catalog.BuildSurfaceMessages("settings-surface", root, dataModel: dataModel);
        messages.Should().ContainSingle(); // v1.0 createSurface embeds components + dataModel

        // Confirm v1.0 @path / @call / @checks / @accessibility / @metadata syntax
        var wireJson = messages[0].ToJsonString();
        wireJson.Should().Contain("\"@path\"");
        wireJson.Should().Contain("\"@call\"");
        wireJson.Should().Contain("\"@checks\"");
        wireJson.Should().Contain("\"@accessibility\"");
        wireJson.Should().Contain("\"@metadata\"");

        // Validate against bundled v1.0 Basic Catalog schema
        var catalog = LoadBundledBasicCatalog(A2uiVersion.V10);
        var validator = new A2uiValidator(catalog);
        var payload = new JsonArray([.. messages.Select(m => (JsonNode?)m.DeepClone())]);
        validator.Validate(payload);

        // Decompile through ExpressDecompiler
        var decompiler = new ExpressDecompiler([catalog], version: "1.0");
        var express = decompiler.Decompile(messages, includeTags: true);
        express.Should().Contain("<a2ui>");
        express.Should().Contain("ChoicePicker(");
        express.Should().Contain("TextField(");
        express.Should().Contain("Event(\"save_settings\"");

        // Re-parse Express back into validated v1.0 messages
        var generator = new A2uiGenerator([Surfacekraft.A2ui.AgentSdk.BasicCatalog.BasicCatalog.GetConfig(A2uiVersion.V10)]);
        var capabilities = new JsonObject
        {
            ["1.0"] = new JsonObject { ["supportedCatalogIds"] = new JsonArray(catalog.CatalogId) },
        };
        var processor = generator.CreateProcessor(capabilities, new ExpressFormatFactory(surfaceId: "settings-surface"));
        var reparsed = processor.ParseResponse(express);
        var reparsedMessages = reparsed.OfType<A2uiPart>().SelectMany(p => p.A2ui).ToList();
        reparsedMessages.Should().Contain(m => m.ContainsKey("createSurface"));

        // Deserialize back via generated FromJson
        var components = messages[0]["createSurface"]!["components"]!.AsArray();
        var nodes = components.Select(c => BasicV10.BasicV10Catalog.FromJson(c!.AsObject())).ToList();
        nodes.Should().ContainSingle(n => n is BasicV10.Column && n.Id == "root");
        nodes.Should().Contain(n => n is BasicV10.ChoicePicker);
        nodes.Should().Contain(n => n is BasicV10.TextField);
    }

    [Fact]
    public void CopilotKitPlayground_122ComponentCatalog_ValidatesAndRoundTripsThroughExpressAndFromJson()
    {
        Playground.PlaygroundCatalog.CatalogId.Should().Be("https://surfacekraft.dev/a2ui/catalogs/playground/v1");
        Playground.PlaygroundCatalog.ProtocolVersion.Should().Be("1.0");
        Playground.PlaygroundCatalog.ComponentNames.Should().HaveCount(122);
        Playground.PlaygroundCatalog.ComponentNames.Should().NotContain(PlaygroundServerOnlyMacros);
        Playground.PlaygroundCatalog.TryGetComponentType("FlightCard").Should().BeNull();
        Playground.PlaygroundCatalog.TryGetComponentType("ProductCard").Should().BeNull();
        Playground.PlaygroundCatalog.TryGetComponentType("WeatherReport").Should().BeNull();
        Playground.PlaygroundCatalog.TryGetComponentType("Stat").Should().Be<Playground.Stat>();
        Playground.PlaygroundCatalog.TryGetComponentType("GraphView").Should().Be<Playground.GraphView>();

        var root = Playground.PlaygroundCatalog.Column(
            Playground.PlaygroundCatalog.Heading(
                text: Playground.PlaygroundCatalog.Literal("Q4 Revenue Overview"),
                subtitle: Playground.PlaygroundCatalog.Literal("Revenue grew 12% on EMEA renewals")),
            Playground.PlaygroundCatalog.Grid(
                children: new Surfacekraft.A2ui.AgentSdk.Builder.V10.ChildList(
                [
                    Playground.PlaygroundCatalog.Stat(
                        label: "Revenue",
                        value: Playground.PlaygroundCatalog.Path("/metrics/revenue"),
                        delta: "+12%",
                        trend: Playground.StatTrend.Up),
                    Playground.PlaygroundCatalog.Stat(
                        label: "Net Retention",
                        value: "118%",
                        delta: "+3%",
                        trend: Playground.StatTrend.Up),
                ]),
                columns: 2),
            Playground.PlaygroundCatalog.Tabs(
            [
                new Playground.TabsTabItem("Summary", Playground.PlaygroundCatalog.Text("Strong EMEA quarter.")),
                new Playground.TabsTabItem("Forecast", Playground.PlaygroundCatalog.Badge("On Track")),
            ]),
            Playground.PlaygroundCatalog.Button(
                label: "Export Report",
                onClick: Playground.PlaygroundCatalog.Event("export_report", new Dictionary<string, Surfacekraft.A2ui.AgentSdk.Builder.V10.DynamicValue>
                {
                    ["quarter"] = "Q4",
                })))
            .WithId("root")
            .WithGap("md");

        var dataModel = new JsonObject
        {
            ["metrics"] = new JsonObject { ["revenue"] = "$4.2M" },
        };

        var messages = Playground.PlaygroundCatalog.BuildSurfaceMessages("playground-1", root, dataModel: dataModel);
        messages.Should().ContainSingle();

        // Validate against pruned 122-component Playground catalog
        var config = LoadPrunedPlaygroundCatalogConfig();
        var catalog = config.TransformedCatalog;
        var validator = new A2uiValidator(catalog);
        var payload = new JsonArray(messages.Select(m => (JsonNode?)m.DeepClone()).ToArray());
        validator.Validate(payload);

        // Decompile to Express DSL and re-parse
        var decompiler = new ExpressDecompiler([catalog], version: "1.0");
        var express = decompiler.Decompile(messages, includeTags: true);
        express.Should().Contain("Heading(\"Q4 Revenue Overview\"");
        express.Should().Contain("Stat(\"Revenue\"");
        express.Should().Contain("Grid(");
        express.Should().Contain("Event(\"export_report\"");

        var generator = new A2uiGenerator([config]);
        var capabilities = new JsonObject
        {
            ["1.0"] = new JsonObject { ["supportedCatalogIds"] = new JsonArray(catalog.CatalogId) },
        };
        var processor = generator.CreateProcessor(capabilities, new ExpressFormatFactory(surfaceId: "playground-1"));
        var reparsed = processor.ParseResponse(express);
        reparsed.OfType<A2uiPart>().SelectMany(p => p.A2ui).Should().Contain(m => m.ContainsKey("createSurface"));

        // Deserialize all flattened components back via PlaygroundCatalog.FromJson
        var flat = messages[0]["createSurface"]!["components"]!.AsArray();
        var nodes = flat.Select(c => Playground.PlaygroundCatalog.FromJson(c!.AsObject())).ToList();
        nodes.Should().ContainSingle(n => n is Playground.Heading);
        nodes.Should().Contain(n => n is Playground.Stat);
        nodes.Should().ContainSingle(n => n is Playground.Tabs);
        nodes.Should().ContainSingle(n => n is Playground.Button);
    }

    [Fact]
    public void CopilotKitPlayground_GraphView_StronglyTypedModelsValidateAndRoundTrip()
    {
        var graph = Playground.PlaygroundCatalog.GraphView(
            nodes:
            [
                new Playground.GraphViewNodeItem(
                    id: "api",
                    label: "API Gateway",
                    subtitle: "Rate limit",
                    group: "Edge",
                    shape: Playground.GraphViewNodeItemShape.Pill),
                new Playground.GraphViewNodeItem(
                    id: "bus",
                    label: "Event Bus",
                    subtitle: "Kafka",
                    group: "Infra",
                    tone: Playground.GraphViewNodeItemTone.Info,
                    weight: 1.5,
                    shape: Playground.GraphViewNodeItemShape.Diamond),
                new Playground.GraphViewNodeItem(
                    id: "billing",
                    label: "Billing Worker",
                    group: "Workers",
                    shape: Playground.GraphViewNodeItemShape.Box),
            ],
            edges:
            [
                new Playground.GraphViewEdgeItem(
                    source: "api",
                    target: "bus",
                    label: "OrderPlaced",
                    weight: 2),
                new Playground.GraphViewEdgeItem(
                    source: "bus",
                    target: "billing",
                    label: "charge",
                    style: Playground.GraphViewEdgeItemStyle.Dashed,
                    tone: Playground.GraphViewEdgeItemTone.Positive,
                    bidirectional: false),
            ],
            title: "Order Pipeline",
            subtitle: "Event-driven topology",
            layout: Playground.GraphViewLayout.Layered,
            direction: Playground.GraphViewDirection.Lr,
            directed: true,
            interactive: true,
            highlight: "bus",
            selectedNode: Playground.PlaygroundCatalog.Path("/graph/selected"),
            actionLabel: "Inspect service",
            height: 380,
            onAction: Playground.PlaygroundCatalog.Event(
                "inspect_service",
                new Dictionary<string, Surfacekraft.A2ui.AgentSdk.Builder.V10.DynamicValue>
                {
                    ["nodeId"] = Playground.PlaygroundCatalog.Path("/graph/selected"),
                }))
            .WithId("root");

        var dataModel = new JsonObject
        {
            ["graph"] = new JsonObject { ["selected"] = "bus" },
        };

        var messages = Playground.PlaygroundCatalog.BuildSurfaceMessages("graph-1", graph, dataModel: dataModel);
        messages.Should().ContainSingle();

        // Validate against Playground catalog
        var config = LoadPrunedPlaygroundCatalogConfig();
        var catalog = config.TransformedCatalog;
        var validator = new A2uiValidator(catalog);
        var payload = new JsonArray(messages.Select(m => (JsonNode?)m.DeepClone()).ToArray());
        validator.Validate(payload);

        // Decompile to Express and re-parse
        var decompiler = new ExpressDecompiler([catalog], version: "1.0");
        var express = decompiler.Decompile(messages, includeTags: true);
        express.Should().Contain("GraphView(");
        express.Should().Contain("Order Pipeline");
        express.Should().Contain("Event(\"inspect_service\"");

        var generator = new A2uiGenerator([config]);
        var capabilities = new JsonObject
        {
            ["1.0"] = new JsonObject { ["supportedCatalogIds"] = new JsonArray(catalog.CatalogId) },
        };
        var processor = generator.CreateProcessor(capabilities, new ExpressFormatFactory(surfaceId: "graph-1"));
        var reparsed = processor.ParseResponse(express);
        reparsed.OfType<A2uiPart>().SelectMany(p => p.A2ui).Should().Contain(m => m.ContainsKey("createSurface"));

        // Deserialize back via generated FromJson
        var flat = messages[0]["createSurface"]!["components"]!.AsArray();
        var parsed = Playground.PlaygroundCatalog.FromJson(flat[0]!.AsObject());
        var parsedGraph = parsed.Should().BeOfType<Playground.GraphView>().Subject;
        parsedGraph.Layout!.Literal!.Value.KnownValue.Should().Be(Playground.GraphViewLayout.Layered);
        parsedGraph.Direction!.Literal!.Value.KnownValue.Should().Be(Playground.GraphViewDirection.Lr);
        parsedGraph.SelectedNode!.Binding!.Path.Should().Be("/graph/selected");
        parsedGraph.Nodes.Literal.Should().HaveCount(3);
        parsedGraph.Edges.Literal.Should().HaveCount(2);
    }

    [Fact]
    public void Enterprise_CustomCatalog_SupportsHyphenatedEnums_DynamicEnums_NestedModels_Functions_AndRoundTrips()
    {
        Enterprise.EnterpriseCatalog.CatalogId.Should().Be("https://enterprise.example.com/a2ui/v1.0/catalog.json");
        Enterprise.EnterpriseCatalog.ProtocolVersion.Should().Be("1.0");
        Enterprise.EnterpriseCatalog.ComponentNames.Should().BeEquivalentTo(["ApprovalCard", "ApprovalCommentInput"]);

        var commentInput = Enterprise.EnterpriseCatalog.ApprovalCommentInput(
            label: "Reviewer Comment",
            value: Enterprise.EnterpriseCatalog.Path("/review/comment"),
            maxLength: 500)
            .WithCheck(new Surfacekraft.A2ui.AgentSdk.Builder.V10.CheckRule(
                Enterprise.EnterpriseCatalog.Functions.HasPermission("approver"),
                "Only approvers may submit comments"));

        var card = Enterprise.EnterpriseCatalog.ApprovalCard(
            title: Enterprise.EnterpriseCatalog.Functions.FormatCurrency(
                Enterprise.EnterpriseCatalog.Path("/request/amount"),
                "USD"),
            priority: Enterprise.ApprovalCardPriority.HighPriority,
            amount: Enterprise.EnterpriseCatalog.Path("/request/amount"),
            urgent: true,
            status: Enterprise.ApprovalCardStatus.WaitingApproval,
            body: commentInput,
            auditTrail:
            [
                new Enterprise.ApprovalCardAuditTrailItem("alice@example.com", "2026-11-24T09:00:00Z", "Submitted"),
                new Enterprise.ApprovalCardAuditTrailItem(Enterprise.EnterpriseCatalog.Path("/reviewer/email"), "2026-11-24T10:15:00Z"),
            ],
            onApprove: Enterprise.EnterpriseCatalog.Event("approve_request", new Dictionary<string, Surfacekraft.A2ui.AgentSdk.Builder.V10.DynamicValue>
            {
                ["requestId"] = Enterprise.EnterpriseCatalog.Path("/request/id"),
            }),
            tags: Enterprise.EnterpriseCatalog.Literal("finance", "q4"))
            .WithId("root");

        // Also test dynamic binding on DynamicEnum<ApprovalCardStatus>
        var dynamicStatusCard = Enterprise.EnterpriseCatalog.ApprovalCard(
            title: "Dynamic status card",
            priority: Enterprise.ApprovalCardPriority.Medium)
            .WithStatus(Enterprise.EnterpriseCatalog.Path("/request/status"));
        dynamicStatusCard.ToJsonObject()["status"]!["@path"]!.GetValue<string>().Should().Be("/request/status");

        var messages = Enterprise.EnterpriseCatalog.BuildSurfaceMessages("approval-1", card);
        messages.Should().ContainSingle();

        // Check hyphenated enum wire values
        var cardWire = messages[0]["createSurface"]!["components"]!.AsArray()
            .Select(n => n!.AsObject())
            .Single(o => o["id"]!.GetValue<string>() == "root");
        cardWire["priority"]!.GetValue<string>().Should().Be("high-priority");
        cardWire["status"]!.GetValue<string>().Should().Be("waiting-approval");

        // Validate against custom enterprise catalog JSON
        var enterpriseCatalog = LoadCatalogFromRepoPath("tests/Surfacekraft.A2ui.SourceGenerator.Tests/TestCatalogs/enterprise-catalog.json", A2uiVersion.V10);
        var validator = new A2uiValidator(enterpriseCatalog);
        var payload = new JsonArray(messages.Select(m => (JsonNode?)m.DeepClone()).ToArray());
        validator.Validate(payload);

        // Decompile through ExpressDecompiler
        var decompiler = new ExpressDecompiler([enterpriseCatalog], version: "1.0");
        var express = decompiler.Decompile(messages, includeTags: true);
        express.Should().Contain("ApprovalCard(");
        express.Should().Contain("ApprovalCommentInput(");
        express.Should().Contain("high-priority");
        express.Should().Contain("waiting-approval");
        express.Should().Contain("formatCurrency(");

        // Deserialize back via generated FromJson
        var roundTripped = Enterprise.ApprovalCard.FromJson(cardWire);
        roundTripped.Priority.KnownValue.Should().Be(Enterprise.ApprovalCardPriority.HighPriority);
        roundTripped.Status.Should().NotBeNull();
        roundTripped.Status!.Literal!.Value.KnownValue.Should().Be(Enterprise.ApprovalCardStatus.WaitingApproval);
        roundTripped.AuditTrail.Should().HaveCount(2);
    }

    [Fact]
    public void VegaChartV10_And_McpV10_GeneratedCatalogs_ValidateAndRoundTrip()
    {
        // VegaChart v1.0
        var vegaSpec = new JsonObject
        {
            ["mark"] = "bar",
            ["data"] = new JsonObject { ["values"] = new JsonArray(new JsonObject { ["a"] = "A", ["b"] = 28 }) },
        };
        var chart = VegaChart.VegaChartCatalog.VegaChart(
            spec: vegaSpec,
            height: 320,
            id: "root");

        var vegaMessages = VegaChart.VegaChartCatalog.BuildSurfaceMessages("vega-1", chart);
        var vegaCatalog = LoadCatalogFromRepoPath("A2UI/catalogs/vegachart/v1/catalog.json", A2uiVersion.V10);
        new A2uiValidator(vegaCatalog).Validate(new JsonArray(vegaMessages.Select(m => (JsonNode?)m.DeepClone()).ToArray()));

        var vegaWire = vegaMessages[0]["createSurface"]!["components"]!.AsArray()[0]!.AsObject();
        var vegaBack = VegaChart.VegaChart.FromJson(vegaWire);
        vegaBack.Height!.NumericValue.Should().Be(320);

        // MCP v1.0
        var mcpApp = Mcp.McpCatalog.McpApp(
            htmlContent: "<html><body>Hello MCP</body></html>",
            title: "MCP Demo",
            allowedTools: ["search_docs"],
            id: "root");

        var mcpMessages = Mcp.McpCatalog.BuildSurfaceMessages("mcp-1", mcpApp);
        var mcpCatalog = LoadCatalogFromRepoPath("A2UI/catalogs/mcp/v1/catalog.json", A2uiVersion.V10);
        new A2uiValidator(mcpCatalog).Validate(new JsonArray(mcpMessages.Select(m => (JsonNode?)m.DeepClone()).ToArray()));

        var mcpWire = mcpMessages[0]["createSurface"]!["components"]!.AsArray()[0]!.AsObject();
        var mcpBack = Mcp.McpApp.FromJson(mcpWire);
        mcpBack.Title!.Literal.Should().Be("MCP Demo");
        mcpBack.AllowedTools.Should().ContainSingle().Which.Should().Be("search_docs");
    }
}
