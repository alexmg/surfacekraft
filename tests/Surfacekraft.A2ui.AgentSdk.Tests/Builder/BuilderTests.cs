using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Builder;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using AwesomeAssertions;
using static Surfacekraft.A2ui.AgentSdk.Builder.V10.ComponentBuilderNodeExtensions;
using V09 = Surfacekraft.A2ui.AgentSdk.Builder.V09;
using V10 = Surfacekraft.A2ui.AgentSdk.Builder.V10;

namespace Surfacekraft.A2ui.AgentSdk.Tests;

/// <summary>
/// Unit tests covering the A2UI Fluent Component Builder API (core, v0.9, and v1.0),
/// mirroring upstream <c>test_pydantic_builders.py</c> and <c>test_pydantic_builders_v1_0.py</c>.
/// </summary>
public sealed class BuilderTests
{
    // =========================================================================
    // v0.9 Model Basics & Strict Validation
    // =========================================================================

    [Fact]
    public void V09_Model_Inheritance_And_Component_Metadata()
    {
        var text = new V09.Text("Hello world");
        text.Should().BeAssignableTo<BuilderBaseModel>();
        text.Should().BeAssignableTo<ComponentBuilderNode>();
        text.Component.Should().Be("Text");
        text.ComponentName.Should().Be("Text");

        var action = V09.A2uiAction.FromEvent("click");
        action.Should().BeAssignableTo<BuilderBaseModel>();

        var binding = new V09.DataBinding("/user/name");
        binding.Should().BeAssignableTo<BuilderBaseModel>();
        binding.Path.Should().Be("/user/name");
        binding.ToJsonObject().ToJsonString().Should().Be("""{"path":"/user/name"}""");
    }

    [Fact]
    public void V09_FromJson_Rejects_Extra_Fields_And_Missing_Required()
    {
        var typo = JsonNode.Parse("""{"component":"Text","text":"Hello","vairant":"h1"}""")!.AsObject();
        var ex = Assert.Throws<A2uiValidationError>(() => V09.Text.FromJson(typo));
        ex.Message.Should().Contain("vairant");
        ex.Message.Should().Contain("extra_forbidden");

        var missingText = JsonNode.Parse("""{"component":"Text"}""")!.AsObject();
        var ex2 = Assert.Throws<A2uiValidationError>(() => V09.Text.FromJson(missingText));
        ex2.Message.Should().Contain("text");

        var missingChild = JsonNode.Parse("""{"component":"Button","action":{"event":{"name":"click"}}}""")!.AsObject();
        var ex3 = Assert.Throws<A2uiValidationError>(() => V09.Button.FromJson(missingChild));
        ex3.Message.Should().Contain("child");

        var missingIcon = JsonNode.Parse("""{"component":"Icon"}""")!.AsObject();
        var ex4 = Assert.Throws<A2uiValidationError>(() => V09.Icon.FromJson(missingIcon));
        ex4.Message.Should().Contain("name");
    }

    [Fact]
    public void V09_Strict_Enums_Reject_Unknown_And_OpenEnums_Accept_Forward_Compatible()
    {
        var known = new V09.Text("Standard Heading", variant: V09.TextVariant.H1);
        known.Variant!.Value.Value.Should().Be("h1");

        Assert.Throws<A2uiValidationError>(() => OpenEnum<V09.TextVariant>.Parse("display-super-large"));
        Assert.Throws<A2uiValidationError>(() => OpenEnum<V09.ButtonVariant>.Parse("brand-gradient"));
        Assert.Throws<A2uiValidationError>(() => OpenEnum<V09.ImageFit>.Parse("custom-smart-crop"));

        var futurePayload = JsonNode.Parse("""{"component":"Text","text":"Hi","variant":"displayLarge"}""")!.AsObject();
        Assert.Throws<A2uiValidationError>(() => V09.Text.FromJson(futurePayload));

        var parsed = V09.Text.FromJson(futurePayload, BuilderValidationOptions.OpenEnums);
        parsed.Variant.Should().NotBeNull();
        parsed.Variant!.Value.Value.Should().Be("displayLarge");
        parsed.Variant.Value.IsKnown.Should().BeFalse();

        var knownPayload = JsonNode.Parse("""{"component":"Text","text":"Hi","variant":"h1"}""")!.AsObject();
        var parsedKnown = V09.Text.FromJson(knownPayload, BuilderValidationOptions.OpenEnums);
        parsedKnown.Variant!.Value.KnownValue.Should().Be(V09.TextVariant.H1);
        parsedKnown.Variant.Value.IsKnown.Should().BeTrue();
    }

    [Fact]
    public void V09_Dynamic_Types_Reject_Coerced_Primitives()
    {
        V09.DynamicString.FromJson(JsonValue.Create("ok")).Literal.Should().Be("ok");
        V09.DynamicNumber.FromJson(JsonValue.Create(42)).IntLiteral.Should().Be(42);
        V09.DynamicNumber.FromJson(JsonValue.Create(3.14)).FloatLiteral.Should().Be(3.14);
        V09.DynamicBoolean.FromJson(JsonValue.Create(true)).Literal.Should().BeTrue();

        // No string-to-number coercion
        Assert.Throws<A2uiValidationError>(() => V09.DynamicNumber.FromJson(JsonValue.Create("100")));
        // No bool-to-number coercion
        Assert.Throws<A2uiValidationError>(() => V09.DynamicNumber.FromJson(JsonValue.Create(true)));
        // No string-to-bool coercion
        Assert.Throws<A2uiValidationError>(() => V09.DynamicBoolean.FromJson(JsonValue.Create("true")));
        // No int-to-bool coercion
        Assert.Throws<A2uiValidationError>(() => V09.DynamicBoolean.FromJson(JsonValue.Create(1)));
        // No int-to-string coercion
        Assert.Throws<A2uiValidationError>(() => V09.DynamicString.FromJson(JsonValue.Create(12345)));
    }

    [Fact]
    public void V09_Action_Enforces_Mutually_Exclusive_OneOf_And_Serializes()
    {
        Assert.Throws<A2uiValidationError>(() => new V09.A2uiAction());
        Assert.Throws<A2uiValidationError>(() => new V09.A2uiAction(
            @event: new V09.ActionEvent("save"),
            functionCall: new V09.OpenUrl("https://example.com")));

        Assert.Throws<A2uiValidationError>(() => V09.A2uiAction.FromJson(new JsonObject()));
        Assert.Throws<A2uiValidationError>(() => V09.A2uiAction.FromJson(
            JsonNode.Parse("""{"event":{"name":"s"},"functionCall":{"call":"c"}}""")!.AsObject()));

        var simple = V09.A2uiAction.FromEvent("simple_event").ToJsonObject();
        JsonNode.DeepEquals(simple, JsonNode.Parse("""{"event":{"name":"simple_event"}}""")).Should().BeTrue();

        var withCtx = V09.A2uiAction.FromEvent(new V09.ActionEvent(
            "server_action",
            new Dictionary<string, V09.DynamicValue>
            {
                ["server"] = "db1",
                ["port"] = 5432,
                ["user"] = new V09.DataBinding("/session/uid"),
            })).ToJsonObject();
        JsonNode.DeepEquals(withCtx, JsonNode.Parse("""
        {
            "event": {
                "name": "server_action",
                "context": {
                    "server": "db1",
                    "port": 5432,
                    "user": {"path": "/session/uid"}
                }
            }
        }
        """)).Should().BeTrue();

        var fnAction = V09.A2uiAction.FromFunctionCall(new V09.OpenUrl("https://a2ui.org")).ToJsonObject();
        JsonNode.DeepEquals(fnAction, JsonNode.Parse("""
        {
            "functionCall": {
                "call": "openUrl",
                "args": {"url": "https://a2ui.org"}
            }
        }
        """)).Should().BeTrue();
    }

    // =========================================================================
    // Flattening, ID Allocation, Slot Boundaries, Shared Children
    // =========================================================================

    [Fact]
    public void Direct_Flatten_And_Prefix_And_PostOrder_Emission()
    {
        var layout = new V09.Card(
            new V09.Column([
                new V09.Text("Title", variant: V09.TextVariant.H2),
                new V09.Button(new V09.Text("Submit"), V09.A2uiAction.FromEvent("submit")),
            ]));

        var comps = layout.Flatten();
        comps.Should().HaveCount(5);
        comps.Select(c => c["component"]!.GetValue<string>())
            .Should().Contain(["Card", "Column", "Text", "Button"]);

        var prefixed = layout.Flatten(prefix: "macro_test");
        prefixed.Should().Contain(c => c["id"]!.GetValue<string>().Contains("macro_test"));

        var ordered = ComponentTreeFlattener.Flatten(
            new V09.Card(
                new V09.Column([new V09.Text("x", id: "leaf")], id: "inner"),
                id: "outer"));
        ordered.Select(c => c["id"]!.GetValue<string>()).Should().Equal("outer__leaf", "outer__inner", "outer");

        // Every child/children reference must appear before its parent.
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var comp in ordered)
        {
            if (comp["child"] is JsonValue childVal)
            {
                seen.Should().Contain(childVal.GetValue<string>());
            }
            if (comp["children"] is JsonArray childArr)
            {
                foreach (var r in childArr)
                {
                    seen.Should().Contain(r!.GetValue<string>());
                }
            }
            seen.Add(comp["id"]!.GetValue<string>());
        }
    }

    [Fact]
    public void Id_Collision_Prevention_Explicit_Before_And_After_Auto()
    {
        var tree = new V09.Column(
            [
                new V09.Text("Explicit text_1", id: "text_1"),
                new V09.Text("Auto-allocated text"),
            ],
            id: "root");
        var ids = ComponentTreeFlattener.Flatten(tree).Select(c => c["id"]!.GetValue<string>()).ToList();
        ids.Should().OnlyHaveUniqueItems();
        ids.Should().Contain("root__text_1");
        ids.Should().Contain("root__text_2");

        // Auto-allocated node declared BEFORE explicit text_1 must still not collide!
        var reordered = new V09.Column(
            [
                new V09.Text("Auto-allocated text"),
                new V09.Text("Explicit text_1", id: "text_1"),
            ],
            id: "root");
        var reorderedIds = ComponentTreeFlattener.Flatten(reordered).Select(c => c["id"]!.GetValue<string>()).ToList();
        reorderedIds.Should().OnlyHaveUniqueItems();
        reorderedIds.Should().Contain("root__text_1");
        reorderedIds.Should().Contain("root__text_2");
    }

    [Fact]
    public void ComponentRef_And_Shared_Child_Deduplication()
    {
        var withRef = ComponentTreeFlattener.Flatten(
            new V09.Column([new ComponentRef("already_on_surface")], id: "wrapper"));
        withRef.Select(c => c["id"]!.GetValue<string>()).Should().Equal("wrapper");
        withRef[0]["children"]!.AsArray().Select(n => n!.GetValue<string>()).Should().Equal("already_on_surface");

        var shared = new V09.Text("Reused", id: "shared");
        var withShared = ComponentTreeFlattener.Flatten(
            new V09.Column([shared, shared], id: "wrapper"));
        withShared.Select(c => c["id"]!.GetValue<string>()).Should().Equal("wrapper__shared", "wrapper");
        withShared[1]["children"]!.AsArray().Select(n => n!.GetValue<string>())
            .Should().Equal("wrapper__shared", "wrapper__shared");
    }

    [Fact]
    public void DynamicChildList_Template_And_Relative_Absolute_Paths()
    {
        var comps = ComponentTreeFlattener.Flatten(
            new V09.List(
                new V09.DynamicChildList(
                    "/employees",
                    new V09.Column(
                        [
                            new V09.Text(new V09.DataBinding("name"), id: "name_text"),
                            new V09.Text(new V09.DataBinding("/company"), id: "company_text"),
                        ],
                        id: "card")),
                id: "employee_list"));

        var byId = comps.ToDictionary(c => c["id"]!.GetValue<string>(), StringComparer.Ordinal);
        JsonNode.DeepEquals(byId["employee_list"]["children"], JsonNode.Parse("""{"path":"/employees","componentId":"employee_list__card"}"""))
            .Should().BeTrue();
        JsonNode.DeepEquals(byId["employee_list__name_text"]["text"], JsonNode.Parse("""{"path":"name"}"""))
            .Should().BeTrue();
        JsonNode.DeepEquals(byId["employee_list__company_text"]["text"], JsonNode.Parse("""{"path":"/company"}"""))
            .Should().BeTrue();
    }

    [Fact]
    public void Bare_ToJsonObject_Keeps_Children_Nested_And_ComponentTree_Works()
    {
        var card = new V09.Card(new V09.Text("Hi", id: "t"), id: "c");
        var dumped = card.ToJsonObject();
        JsonNode.DeepEquals(dumped["child"], JsonNode.Parse("""{"component":"Text","id":"t","text":"Hi","variant":"body"}"""))
            .Should().BeTrue();

        var tree = new ComponentTree(card, surfaceId: "s1");
        tree.SurfaceId.Should().Be("s1");
        tree.Flatten().Should().HaveCount(2);
        tree.ToJson().Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void V09_Aliases_Checks_Tabs_ChoicePicker_Functions_And_Envelopes()
    {
        // ValidationRegexp alias
        var tf = new V09.TextField("ZIP", validationRegexp: "^[0-9]{5}$", id: "zip");
        var tfWire = ComponentTreeFlattener.Flatten(tf)[0];
        tfWire["validationRegexp"]!.GetValue<string>().Should().Be("^[0-9]{5}$");
        tfWire.ContainsKey("validation_regexp").Should().BeFalse();

        var tfParsed = V09.TextField.FromJson(
            JsonNode.Parse("""{"component":"TextField","label":"ZIP","validationRegexp":"^[0-9]{5}$"}""")!.AsObject());
        tfParsed.ValidationRegexp.Should().Be("^[0-9]{5}$");

        // CheckRule with bool, DataBinding, FunctionCall
        new V09.CheckRule(true, "m").ToJsonObject()["condition"]!.GetValue<bool>().Should().BeTrue();
        JsonNode.DeepEquals(
            new V09.CheckRule(new V09.DataBinding("/agreed"), "m").ToJsonObject()["condition"],
            JsonNode.Parse("""{"path":"/agreed"}""")).Should().BeTrue();
        JsonNode.DeepEquals(
            new V09.CheckRule(new V09.Required("x"), "m").ToJsonObject()["condition"],
            JsonNode.Parse("""{"call":"required","args":{"value":"x"}}""")).Should().BeTrue();

        // FunctionCall returnType omitted when unset, emitted when set
        var noRet = new V09.FunctionCall("validateEmail");
        noRet.ReturnType.Should().BeNull();
        JsonNode.DeepEquals(noRet.ToJsonObject(), JsonNode.Parse("""{"call":"validateEmail"}""")).Should().BeTrue();
        var withRet = new V09.FunctionCall("itemCount", returnType: "number");
        JsonNode.DeepEquals(withRet.ToJsonObject(), JsonNode.Parse("""{"call":"itemCount","returnType":"number"}""")).Should().BeTrue();

        // Tabs + TabItem flattening
        var tabs = new V09.Tabs(
            [
                new V09.TabItem("Tab 1", new V09.Text("First Tab Content", id: "tab1_txt")),
                new V09.TabItem("Tab 2", new V09.Button(new V09.Text("Click"), V09.A2uiAction.FromEvent("click"), id: "tab2_btn")),
            ],
            id: "my_tabs");
        var tabComps = ComponentTreeFlattener.Flatten(tabs);
        tabComps.Should().HaveCount(4);
        var tabsWire = tabComps.Single(c => c["id"]!.GetValue<string>() == "my_tabs");
        tabsWire["tabs"]![0]!["child"]!.GetValue<string>().Should().Be("my_tabs__tab1_txt");
        tabsWire["tabs"]![0]!["title"]!.GetValue<string>().Should().Be("Tab 1");
        tabsWire["tabs"]![1]!["child"]!.GetValue<string>().Should().Be("my_tabs__tab2_btn");

        // ChoicePicker + ChoicePickerOption
        var picker = new V09.ChoicePicker(
            [new V09.ChoicePickerOption("Option 1", "opt1"), new V09.ChoicePickerOption("Option 2", "opt2")],
            new[] { "opt1" },
            id: "my_picker");
        var pickerWire = ComponentTreeFlattener.Flatten(picker).Single();
        JsonNode.DeepEquals(pickerWire["options"]![0], JsonNode.Parse("""{"label":"Option 1","value":"opt1"}""")).Should().BeTrue();

        // All 14 v0.9 functions instantiate cleanly
        var v09Fns = new V09.FunctionCall[]
        {
            new V09.Required("x"),
            new V09.Regex("abc", "^[a-z]+$"),
            new V09.Length("abc", min: 1, max: 5),
            new V09.Numeric(5, min: 0, max: 10),
            new V09.Email("a@b.com"),
            new V09.FormatString("Hi ${/name}"),
            new V09.FormatNumber(1234.5, decimals: 2, grouping: true),
            new V09.FormatCurrency(99.9, "USD", decimals: 2, grouping: true),
            new V09.FormatDate("2026-01-01", "yyyy-MM-dd"),
            new V09.Pluralize(2, other: "items", one: "item", zero: "none"),
            new V09.OpenUrl("https://a2ui.org"),
            new V09.And([true, new V09.DataBinding("/ok")]),
            new V09.Or([false, new V09.DataBinding("/ok")]),
            new V09.Not(new V09.DataBinding("/disabled")),
        };
        v09Fns.Should().HaveCount(14);
        v09Fns.Select(f => f.Call).Should().OnlyHaveUniqueItems();

        // Message envelopes
        var createMsg = new V09.CreateSurfaceMessage(new V09.CreateSurface("my-surface", "org.a2ui.basic"));
        var updateMsg = new V09.UpdateComponentsMessage(new V09.UpdateComponents("my-surface", new V09.Column([new V09.Text("Status")]).Flatten()));
        var deleteMsg = new V09.DeleteSurfaceMessage(new V09.DeleteSurface("my-surface"));
        createMsg.ToJsonObject()["version"]!.GetValue<string>().Should().Be("v0.9");
        updateMsg.ToJsonObject()["updateComponents"]!["components"]!.AsArray().Should().HaveCount(2);
        deleteMsg.ToJsonObject()["deleteSurface"]!["surfaceId"]!.GetValue<string>().Should().Be("my-surface");
    }

    // =========================================================================
    // v1.0 Protocol Builders, Envelope Mixins, Extensions & Custom Subclasses
    // =========================================================================

    [Fact]
    public void V10_DataBinding_FunctionCall_Action_And_Accessibility()
    {
        var text = new V10.Text("Hello v1.0");
        text.Should().BeAssignableTo<V10.ComponentBuilderNode>();
        text.Component.Should().Be("Text");

        var binding = new V10.DataBinding("/items/selected");
        JsonNode.DeepEquals(binding.ToJsonObject(), JsonNode.Parse("""{"@path":"/items/selected"}""")).Should().BeTrue();

        var fc = new V10.FormatString("Hello ${/user/name}");
        JsonNode.DeepEquals(fc.ToJsonObject(), JsonNode.Parse("""{"@call":"formatString","args":{"value":"Hello ${/user/name}"}}"""))
            .Should().BeTrue();

        var action = V10.A2uiAction.FromEvent(new V10.ActionEvent(
            "select_item",
            context: new Dictionary<string, V10.DynamicValue>
            {
                ["itemId"] = new V10.DataBinding("/selected/id"),
                ["format"] = "compact",
            },
            userMessage: new V10.FormatString("Selected item ${/selected/id}")));
        JsonNode.DeepEquals(action.ToJsonObject(), JsonNode.Parse("""
        {
            "event": {
                "name": "select_item",
                "context": {
                    "itemId": {"@path": "/selected/id"},
                    "format": "compact"
                },
                "userMessage": {
                    "@call": "formatString",
                    "args": {"value": "Selected item ${/selected/id}"}
                }
            }
        }
        """)).Should().BeTrue();

        // Action oneOf enforcement
        Assert.Throws<A2uiValidationError>(() => new V10.A2uiAction());
        Assert.Throws<A2uiValidationError>(() => new V10.A2uiAction(
            @event: new V10.ActionEvent("evt"),
            functionCall: new V10.OpenUrl("https://example.com")));

        // AccessibilityAttributes -> @accessibility
        var acc = new V10.AccessibilityAttributes(
            label: "Dismiss alert dialog",
            live: V10.AccessibilityLive.Assertive,
            hidden: false);
        var dismissText = new V10.Text("Dismiss", id: "dismiss_text", accessibility: acc);
        var flat = ComponentTreeFlattener.Flatten(dismissText);
        flat.Should().HaveCount(1);
        flat[0].ContainsKey("accessibility").Should().BeFalse();
        JsonNode.DeepEquals(flat[0]["@accessibility"], JsonNode.Parse("""{"label":"Dismiss alert dialog","live":"assertive","hidden":false}"""))
            .Should().BeTrue();
        var roundTripped = V10.Text.FromJson(flat[0]);
        roundTripped.Accessibility.Should().Be(acc);
    }

    [Fact]
    public void V10_CatalogId_Extensions_Metadata_WithExtension_And_SetSurfaceExtensions()
    {
        var text = new V10.Text(
            "Special",
            id: "custom_text",
            catalogId: "https://custom.org/catalog.json",
            extensions: new Dictionary<string, JsonNode?>
            {
                ["custom_ext"] = new JsonObject { ["key"] = "value" },
            });

        var flat = ComponentTreeFlattener.Flatten(text);
        flat[0]["@catalogId"]!.GetValue<string>().Should().Be("https://custom.org/catalog.json");
        JsonNode.DeepEquals(flat[0]["@metadata"], JsonNode.Parse("""{"extensions":{"custom_ext":{"key":"value"}}}"""))
            .Should().BeTrue();
        flat[0].ContainsKey("catalogId").Should().BeFalse();
        flat[0].ContainsKey("metadata").Should().BeFalse();

        var roundTripped = V10.Text.FromJson(flat[0]);
        roundTripped.Extensions.Should().ContainKey("custom_ext");

        // Invalid UAX #31 extension key rejected
        Assert.Throws<A2uiValidationError>(() => new V10.Text(
            "Bad ext",
            extensions: new Dictionary<string, JsonNode?> { ["invalid-key!"] = JsonValue.Create(1) }));

        // Metadata property & fluent WithExtension
        var fluent = new V10.Text("Fluent", id: "fluent_text");
        fluent.Metadata = JsonNode.Parse("""{"extensions":{"a":1}}""")!.AsObject();
        fluent = fluent.WithExtension("b", "two");
        JsonNode.DeepEquals(fluent.Metadata, JsonNode.Parse("""{"extensions":{"a":1,"b":"two"}}""")).Should().BeTrue();
        var flatFluent = ComponentTreeFlattener.Flatten(fluent);
        JsonNode.DeepEquals(flatFluent[0]["@metadata"], JsonNode.Parse("""{"extensions":{"a":1,"b":"two"}}""")).Should().BeTrue();

        Assert.Throws<A2uiValidationError>(() => fluent.WithExtension("bad-key!", 2));

        // SurfaceExtensions.SetSurfaceExtensions on CreateSurfaceMessage & raw JsonObject
        var createMsg = V10.CreateSurfaceMessage.FromJson(JsonNode.Parse("""
        {
            "version": "1.0",
            "createSurface": {
                "surfaceId": "s1",
                "catalogId": "https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json",
                "components": []
            }
        }
        """)!.AsObject());

        var updatedMsgs = V10.SurfaceExtensions.SetSurfaceExtensions(
            [createMsg],
            extensions: new Dictionary<string, JsonNode?> { ["surfaceExt"] = new JsonObject { ["theme"] = "dark" } },
            surfaceId: "s1");
        var updatedCreate = Assert.IsType<V10.CreateSurfaceMessage>(updatedMsgs[0]);
        updatedCreate.CreateSurface.Metadata.Should().NotBeNull();
        updatedCreate.CreateSurface.Metadata!.Extensions!["surfaceExt"]!["theme"]!.GetValue<string>().Should().Be("dark");

        var rawUpdated = V10.SurfaceExtensions.SetSurfaceExtensions(
            [createMsg.ToJsonObject()],
            extensions: new Dictionary<string, JsonNode?> { ["surfaceExt"] = new JsonObject { ["theme"] = "light" } },
            surfaceId: "s1");
        JsonNode.DeepEquals(
            rawUpdated[0]["createSurface"]!["metadata"],
            JsonNode.Parse("""{"extensions":{"surfaceExt":{"theme":"light"}}}""")).Should().BeTrue();

        Assert.Throws<A2uiValidationError>(() => V10.SurfaceExtensions.SetSurfaceExtensions(
            [createMsg],
            extensions: new Dictionary<string, JsonNode?> { ["bad-key!"] = JsonValue.Create(1) },
            surfaceId: "s1"));
    }

    [Theory]
    [InlineData("@")]
    [InlineData("")]
    public void V10_Envelope_Validation_Accepts_AtPrefixed_And_Legacy_Bare_Keys(string prefix)
    {
        var json = JsonNode.Parse($$$"""
        {
            "component": "TextField",
            "id": "name",
            "label": "Name",
            "value": {"@path": "/name"},
            "{{{prefix}}}catalogId": "https://custom.org/catalog.json",
            "{{{prefix}}}accessibility": {"label": "Your name"},
            "{{{prefix}}}metadata": {"extensions": {"ext": 1}},
            "{{{prefix}}}checks": [
                {
                    "condition": {
                        "@call": "required",
                        "args": {"value": {"@path": "/name"}}
                    }
                }
            ]
        }
        """)!.AsObject();

        var tf = V10.TextField.FromJson(json);
        tf.CatalogId.Should().Be("https://custom.org/catalog.json");
        tf.Accessibility.Should().NotBeNull();
        tf.Accessibility!.Label!.Literal.Should().Be("Your name");
        tf.Extensions.Should().ContainKey("ext");
        tf.Checks.Should().HaveCount(1);

        var dumped = tf.ToJsonObject();
        dumped["@catalogId"]!.GetValue<string>().Should().Be("https://custom.org/catalog.json");
        dumped["@accessibility"]!["label"]!.GetValue<string>().Should().Be("Your name");
        dumped["@metadata"]!["extensions"]!["ext"]!.GetValue<long>().Should().Be(1);
        dumped["@checks"]!.AsArray().Should().HaveCount(1);
        dumped.ContainsKey("catalogId").Should().BeFalse();
        dumped.ContainsKey("accessibility").Should().BeFalse();
        dumped.ContainsKey("metadata").Should().BeFalse();
        dumped.ContainsKey("checks").Should().BeFalse();
    }

    [Fact]
    public void V10_All_18_Components_14_Functions_OpenEnums_And_EndToEnd_Envelopes()
    {
        // All 18 v1.0 components
        var components = new ComponentBuilderNode[]
        {
            new V10.AudioPlayer("https://example.com/audio.mp3", description: "Podcast"),
            new V10.Button(new V10.Text("Save"), V10.A2uiAction.FromEvent("save"), variant: V10.ButtonVariant.Primary),
            new V10.Card(new V10.Text("Body")),
            new V10.CheckBox("Agree", true),
            new V10.ChoicePicker([new V10.ChoicePickerOption("Opt 1", "1")], new[] { "1" }),
            new V10.Column([new V10.Text("A")]),
            new V10.DateTimeInput("2026-10-08", enableDate: true),
            new V10.Divider(V10.DividerAxis.Horizontal),
            new V10.Icon(V10.IconName.Check),
            new V10.Image("https://example.com/img.png", fit: V10.ImageFit.Cover),
            new V10.List(new V10.DynamicChildList("/users", new V10.Text(new V10.DataBinding("name")))),
            new V10.Modal(
                new V10.Button(new V10.Text("Open"), V10.A2uiAction.FromEvent("open")),
                new V10.Text("Modal body")),
            new V10.Row([new V10.Text("Left"), new V10.Text("Right")]),
            new V10.Slider(max: 100.0, value: 50.0, min: 0.0, steps: 10.0),
            new V10.Tabs([new V10.TabItem("Tab 1", new V10.Text("Content 1"))]),
            new V10.Text("Hello", variant: V10.TextVariant.Caption),
            new V10.TextField(
                "Username",
                new V10.DataBinding("/username"),
                placeholder: "Enter username",
                checks:
                [
                    new V10.CheckRule(new V10.Required(new V10.DataBinding("/username"))),
                    new V10.CheckRule(new V10.Length(new V10.DataBinding("/username"), min: 3, max: 20), "3-20 chars"),
                ]),
            new V10.Video("https://example.com/video.mp4", posterUrl: new V10.DataBinding("/poster")),
        };
        components.Select(c => c.Component).Distinct().Should().HaveCount(18);

        // v1.0 IconNameSvgPath supports DynamicString
        var svgIcon = new V10.Icon(new V10.IconNameSvgPath(new V10.DataBinding("/icons/logo")));
        JsonNode.DeepEquals(svgIcon.ToJsonObject()["name"], JsonNode.Parse("""{"svgPath":{"@path":"/icons/logo"}}"""))
            .Should().BeTrue();

        // All 14 v1.0 functions
        var v10Fns = new V10.FunctionCall[]
        {
            new V10.Required(new V10.DataBinding("/field")),
            new V10.Regex(new V10.DataBinding("/code"), "^[A-Z]{3}$"),
            new V10.Length(new V10.DataBinding("/name"), min: 1, max: 50),
            new V10.Numeric(new V10.DataBinding("/count"), min: 0, max: 100),
            new V10.Email(new V10.DataBinding("/email")),
            new V10.FormatString("Hello ${/name}"),
            new V10.FormatNumber(1234.56, decimals: 2),
            new V10.FormatCurrency(100.5, "USD"),
            new V10.FormatDate("2026-10-08", "YYYY-MM-DD"),
            new V10.Pluralize(2, other: "items", one: "item"),
            new V10.OpenUrl(new V10.DataBinding("/docs/url")),
            new V10.And([true, new V10.DataBinding("/a")]),
            new V10.Or([false, new V10.DataBinding("/b")]),
            new V10.Not(new V10.DataBinding("/c")),
        };
        v10Fns.Should().HaveCount(14);
        v10Fns.Select(f => f.Call).Should().OnlyHaveUniqueItems();

        // v1.0 OpenEnums + @path/@call parsing
        var futureText = JsonNode.Parse("""{"component":"Text","text":{"@path":"/x"},"variant":"futureVariant"}""")!.AsObject();
        Assert.Throws<A2uiValidationError>(() => V10.Text.FromJson(futureText));
        var parsedFuture = V10.Text.FromJson(futureText, BuilderValidationOptions.OpenEnums);
        parsedFuture.TextValue.Binding.Should().Be(new V10.DataBinding("/x"));
        parsedFuture.Variant!.Value.Value.Should().Be("futureVariant");

        // v1.0 DynamicValue literal object rejects single-@ keys, allows @@ escaped keys
        Assert.Throws<A2uiValidationError>(() => V10.DynamicValue.FromLiteralObject(
            JsonNode.Parse("""{"@reserved":"no"}""")!.AsObject()));
        var escapedObj = V10.DynamicValue.FromLiteralObject(
            JsonNode.Parse("""{"@@escaped":"yes","normal":1}""")!.AsObject());
        escapedObj.ToJsonNode()!["@@escaped"]!.GetValue<string>().Should().Be("yes");

        // End-to-end CreateSurfaceMessage with inline components and dataModel
        var flat = ComponentTreeFlattener.Flatten(
            new V10.Card(
                new V10.Column([
                    new V10.Text("User Settings", weight: 1.0),
                    new V10.Video("https://example.com/intro.mp4", posterUrl: new V10.DataBinding("/avatar")),
                ]),
                id: "main_card"),
            rootId: "main_card");

        var createMsg = new V10.CreateSurfaceMessage(
            new V10.CreateSurface(
                surfaceId: "settings_surface",
                catalogId: V10.BasicCatalogV10.CatalogId,
                components: flat,
                dataModel: JsonNode.Parse("""{"avatar":"https://example.com/a.png"}""")!.AsObject()));
        var createWire = createMsg.ToJsonObject();
        createWire["version"]!.GetValue<string>().Should().Be("1.0");
        createWire["createSurface"]!["components"]!.AsArray().Should().HaveCount(4);
        createWire["createSurface"]!["dataModel"]!["avatar"]!.GetValue<string>().Should().Be("https://example.com/a.png");
    }

    // =========================================================================
    // v1.0 Custom Subclasses, [DefaultCatalogId], Precedence & Disambiguation
    // =========================================================================

    private const string CustomCatalogId = "https://example.com/catalogs/custom/v1/catalog.json";

    [DefaultCatalogId(CustomCatalogId)]
    private sealed class CustomBadge : V10.ComponentBuilderNode
    {
        internal CustomBadge() => Label = string.Empty;

        public CustomBadge(string label, string? id = null)
        {
            Id = id;
            Label = label;
        }

        public override string Component => "CustomBadge";

        [BuilderProperty("label", Required = true, Order = 1)]
        public string Label { get; set; }

        public static CustomBadge FromJson(JsonObject json) => FromJson<CustomBadge>(json);
    }

    [DefaultCatalogId(CustomCatalogId)]
    private abstract class FooCatalogNode : V10.ComponentBuilderNode
    {
    }

    private sealed class FooTile : FooCatalogNode
    {
        public FooTile(
            string subtitle = "sub",
            string? id = null,
            IDictionary<string, JsonNode?>? extensions = null)
        {
            Id = id;
            Subtitle = subtitle;
            if (extensions is not null) Extensions = new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal);
        }

        public override string Component => "FooTile";

        [BuilderProperty("subTitle", Order = 1)]
        public string Subtitle { get; set; } = "sub";
    }

    private sealed class CustomEnvelopeProps : V10.ComponentBuilderNode
    {
        internal CustomEnvelopeProps() => MetadataProp = string.Empty;

        public override string Component => "CustomEnvelopeProps";

        [BuilderProperty("metadata", Required = true, Order = 1)]
        public string MetadataProp { get; set; }

        [BuilderProperty("catalogId", Order = 2)]
        public string? CatalogIdProp { get; set; }

        [BuilderProperty("accessibility", Order = 3)]
        public string? AccessibilityProp { get; set; }

        [BuilderProperty("extensions", Order = 4)]
        public string? ExtensionsProp { get; set; }

        public static CustomEnvelopeProps FromJson(JsonObject json) => FromJson<CustomEnvelopeProps>(json);
    }

    [Fact]
    public void V10_Custom_Subclass_DefaultCatalogId_DuplicateKey_Rejection_And_Disambiguation()
    {
        var badge = new CustomBadge("NEW", id: "b1");
        var flat = ComponentTreeFlattener.Flatten(badge);
        JsonNode.DeepEquals(flat[0], JsonNode.Parse($$"""
        {
            "component": "CustomBadge",
            "id": "b1",
            "@catalogId": "{{CustomCatalogId}}",
            "label": "NEW"
        }
        """)).Should().BeTrue();

        var parsedBare = CustomBadge.FromJson(JsonNode.Parse("""
        {"component":"CustomBadge","id":"b2","catalogId":"https://example.com/other.json","label":"ALT"}
        """)!.AsObject());
        parsedBare.CatalogId.Should().Be("https://example.com/other.json");

        var parsedAt = CustomBadge.FromJson(JsonNode.Parse("""
        {"component":"CustomBadge","id":"b3","@catalogId":"https://example.com/at.json","label":"AT"}
        """)!.AsObject());
        parsedAt.CatalogId.Should().Be("https://example.com/at.json");

        // Inherited [DefaultCatalogId] + custom wire alias
        var tile = new FooTile(
            id: "t1",
            extensions: new Dictionary<string, JsonNode?>
            {
                ["analytics"] = new JsonObject { ["view"] = "tile" },
            });
        var flatTile = ComponentTreeFlattener.Flatten(tile);
        JsonNode.DeepEquals(flatTile[0], JsonNode.Parse($$$$"""
        {
            "component": "FooTile",
            "id": "t1",
            "@catalogId": "{{{{CustomCatalogId}}}}",
            "@metadata": {"extensions": {"analytics": {"view": "tile"}}},
            "subTitle": "sub"
        }
        """)).Should().BeTrue();

        // Duplicate @catalogId + catalogId rejected on model without disambiguated catalogId property
        var dupEx = Assert.Throws<A2uiValidationError>(() => CustomBadge.FromJson(JsonNode.Parse("""
        {
            "component": "CustomBadge",
            "id": "b4",
            "@catalogId": "https://example.com/at-wins.json",
            "catalogId": "https://example.com/bare-loses.json",
            "label": "WIN"
        }
        """)!.AsObject()));
        dupEx.Message.Should().Contain("catalogId");

        // Disambiguated custom bare fields coexist with @-prefixed envelope properties!
        var customNode = CustomEnvelopeProps.FromJson(JsonNode.Parse($$$$"""
        {
            "component": "CustomEnvelopeProps",
            "id": "cep1",
            "metadata": "custom-meta",
            "catalogId": "custom-cat",
            "accessibility": "custom-a11y",
            "extensions": "custom-ext",
            "@catalogId": "{{{{CustomCatalogId}}}}",
            "@accessibility": {"label": "A11y label"},
            "@metadata": {"extensions": {"trace": {"step": 1}}}
        }
        """)!.AsObject());

        customNode.MetadataProp.Should().Be("custom-meta");
        customNode.CatalogIdProp.Should().Be("custom-cat");
        customNode.AccessibilityProp.Should().Be("custom-a11y");
        customNode.ExtensionsProp.Should().Be("custom-ext");
        customNode.CatalogId.Should().Be(CustomCatalogId);
        customNode.Accessibility.Should().Be(new V10.AccessibilityAttributes(label: "A11y label"));
        customNode.Extensions!["trace"]!["step"]!.GetValue<long>().Should().Be(1);

        var flatCustom = ComponentTreeFlattener.Flatten(customNode);
        JsonNode.DeepEquals(flatCustom[0], JsonNode.Parse($$$$"""
        {
            "component": "CustomEnvelopeProps",
            "id": "cep1",
            "@catalogId": "{{{{CustomCatalogId}}}}",
            "@accessibility": {"label": "A11y label"},
            "@metadata": {"extensions": {"trace": {"step": 1}}},
            "metadata": "custom-meta",
            "catalogId": "custom-cat",
            "accessibility": "custom-a11y",
            "extensions": "custom-ext"
        }
        """)).Should().BeTrue();
    }
}
