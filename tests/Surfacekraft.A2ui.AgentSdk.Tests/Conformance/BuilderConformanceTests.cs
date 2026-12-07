using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Builder;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;
using V09 = Surfacekraft.A2ui.AgentSdk.Builder.V09;
using V10 = Surfacekraft.A2ui.AgentSdk.Builder.V10;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

/// <summary>
/// Conformance tests executing <c>A2UI/conformance/agent/builder/builder.yaml</c>
/// against all 22 golden JSON fixtures (11 v0.9 + 11 v1.0) and validating each
/// golden payload against the bundled Basic Catalog schema and topology rules.
/// </summary>
public sealed class BuilderConformanceTests
{
    private const string SuiteRelativePath = "agent/builder/builder.yaml";

    private static readonly Lazy<IReadOnlyList<BuilderCase>> LoadedCases = new(LoadCases);
    private static readonly ConcurrentDictionary<string, A2uiCatalog> BasicCatalogCache = new(StringComparer.Ordinal);

    public static IEnumerable<object[]> AllCases() =>
        LoadedCases.Value.Select(c => new object[] { c.Id });

    [Theory]
    [MemberData(nameof(AllCases))]
    public void Builder_Output_Matches_Golden(string caseId)
    {
        var testCase = GetCase(caseId);
        var actual = RunCase(testCase);
        var expected = LoadGolden(testCase);

        var actualArr = new JsonArray(actual.Select(m => m.DeepClone()).ToArray());
        AssertJsonEqual(expected, actualArr, $"[{testCase.Id}] {testCase.Description}");
    }

    [Theory]
    [MemberData(nameof(AllCases))]
    public void Golden_Is_Spec_Valid(string caseId)
    {
        var testCase = GetCase(caseId);
        var golden = LoadGolden(testCase);
        ValidatePayload(golden, testCase);
    }

    [Fact]
    public void Suite_Covers_Every_Golden_File()
    {
        var goldenDir = Path.Combine(ConformanceTestHelper.ConformanceDir, "agent", "builder", "golden");
        var onDisk = Directory.GetFiles(goldenDir, "*.json", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(goldenDir, p).Replace('\\', '/'))
            .ToHashSet(StringComparer.Ordinal);

        var declared = LoadedCases.Value
            .Select(c => c.Golden)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(onDisk, declared);
        Assert.Equal(22, LoadedCases.Value.Count);
    }

    // =========================================================================
    // Suite Execution
    // =========================================================================

    private static BuilderCase GetCase(string id) =>
        LoadedCases.Value.First(c => string.Equals(c.Id, id, StringComparison.Ordinal));

    private static List<JsonObject> RunCase(BuilderCase testCase)
    {
        var isV10 = string.Equals(testCase.Version, "v1.0", StringComparison.Ordinal);
        IReadOnlyList<JsonObject> components;

        if (testCase.Input is JsonArray arr)
        {
            var nodes = arr
                .Select(item => (ComponentBuilderNode)BuildAst(item!, testCase.Version)!)
                .ToList();
            components = ComponentTreeFlattener.Flatten(nodes, rootId: testCase.RootId);
        }
        else
        {
            var root = (ComponentBuilderNode)BuildAst(testCase.Input!, testCase.Version)!;
            components = ComponentTreeFlattener.Flatten(root, rootId: testCase.RootId);
        }

        var messages = new List<BuilderBaseModel>();

        if (!string.IsNullOrEmpty(testCase.CatalogId))
        {
            if (isV10)
            {
                messages.Add(new V10.CreateSurfaceMessage(
                    new V10.CreateSurface(testCase.SurfaceId, catalogId: testCase.CatalogId)));
                messages.Add(new V10.UpdateComponentsMessage(
                    new V10.UpdateComponents(testCase.SurfaceId, components)));
                if (testCase.DataModel is not null)
                {
                    foreach (var (path, value) in testCase.DataModel)
                    {
                        messages.Add(new V10.UpdateDataModelMessage(
                            new V10.UpdateDataModel(testCase.SurfaceId, path: path, value: value?.DeepClone())));
                    }
                }
            }
            else
            {
                messages.Add(new V09.CreateSurfaceMessage(
                    new V09.CreateSurface(testCase.SurfaceId, testCase.CatalogId!)));
                messages.Add(new V09.UpdateComponentsMessage(
                    new V09.UpdateComponents(testCase.SurfaceId, components)));
                if (testCase.DataModel is not null)
                {
                    foreach (var (path, value) in testCase.DataModel)
                    {
                        messages.Add(new V09.UpdateDataModelMessage(
                            new V09.UpdateDataModel(testCase.SurfaceId, path: path, value: value?.DeepClone())));
                    }
                }
            }
        }
        else
        {
            if (isV10)
            {
                messages.Add(new V10.UpdateComponentsMessage(
                    new V10.UpdateComponents(testCase.SurfaceId, components)));
            }
            else
            {
                messages.Add(new V09.UpdateComponentsMessage(
                    new V09.UpdateComponents(testCase.SurfaceId, components)));
            }
        }

        return messages.Select(m => m.ToJsonObject()).ToList();
    }

    // =========================================================================
    // Declarative AST Construction from builder.yaml Sentinels
    // =========================================================================

    private static object? BuildAst(JsonNode? node, string version)
    {
        var isV10 = string.Equals(version, "v1.0", StringComparison.Ordinal);

        if (node is null)
        {
            return null;
        }

        if (node is JsonArray arr)
        {
            return arr.Select(item => BuildAst(item, version)).ToList();
        }

        if (node is not JsonObject obj)
        {
            return UnwrapPrimitive(node);
        }

        if (obj.TryGetPropertyValue("$bind", out var bindNode))
        {
            var path = bindNode!.GetValue<string>();
            return isV10 ? new V10.DataBinding(path) : new V09.DataBinding(path);
        }

        if (obj.TryGetPropertyValue("$componentRef", out var refNode))
        {
            return new ComponentRef(refNode!.GetValue<string>());
        }

        if (obj.TryGetPropertyValue("$dynamicChildList", out var dynNode))
        {
            var spec = (JsonObject)dynNode!;
            var path = spec["path"]!.GetValue<string>();
            var template = (ComponentBuilderNode)BuildAst(spec["template"], version)!;
            return isV10
                ? new V10.DynamicChildList(path, template)
                : new V09.DynamicChildList(path, template);
        }

        if (obj.TryGetPropertyValue("$checkRule", out var checkNode))
        {
            var spec = (JsonObject)checkNode!;
            var cond = BuildAst(spec["condition"], version)!;
            var msg = spec["message"]?.GetValue<string>();
            if (isV10)
            {
                V10.CheckCondition v10Cond = cond switch
                {
                    V10.DataBinding b => b,
                    V10.FunctionCall f => f,
                    _ => throw new InvalidOperationException($"Unsupported v1.0 CheckRule condition: {cond.GetType().Name}"),
                };
                return new V10.CheckRule(v10Cond, msg);
            }

            return new V09.CheckRule(ToV09DynamicBoolean(cond), msg!);
        }

        if (obj.TryGetPropertyValue("$accessibility", out var accNode))
        {
            var spec = (JsonObject)accNode!;
            if (isV10)
            {
                return new V10.AccessibilityAttributes(
                    label: spec.TryGetPropertyValue("label", out var l) ? ToV10DynamicString(BuildAst(l, version)!) : null,
                    description: spec.TryGetPropertyValue("description", out var d) ? ToV10DynamicString(BuildAst(d, version)!) : null,
                    live: ParseOptionalEnum<V10.AccessibilityLive>(spec, "live"),
                    hidden: spec.TryGetPropertyValue("hidden", out var h) && h is not null
                        ? ToV10DynamicBoolean(BuildAst(h, version)!)
                        : null);
            }

            return new V09.AccessibilityAttributes(
                label: spec.TryGetPropertyValue("label", out var vl) ? ToV09DynamicString(BuildAst(vl, version)!) : null,
                description: spec.TryGetPropertyValue("description", out var vd) ? ToV09DynamicString(BuildAst(vd, version)!) : null);
        }

        if (obj.TryGetPropertyValue("$action", out var actionNode))
        {
            return BuildAction((JsonObject)actionNode!, isV10);
        }

        if (obj.TryGetPropertyValue("$tabItem", out var tabNode))
        {
            var spec = (JsonObject)tabNode!;
            var child = (ComponentBuilderNode)BuildAst(spec["child"], version)!;
            return isV10
                ? new V10.TabItem(ToV10DynamicString(BuildAst(spec["title"], version)!), child)
                : new V09.TabItem(ToV09DynamicString(BuildAst(spec["title"], version)!), child);
        }

        if (obj.TryGetPropertyValue("$choiceOption", out var optNode))
        {
            var spec = (JsonObject)optNode!;
            var val = spec["value"]!.GetValue<string>();
            return isV10
                ? new V10.ChoicePickerOption(ToV10DynamicString(BuildAst(spec["label"], version)!), val)
                : new V09.ChoicePickerOption(ToV09DynamicString(BuildAst(spec["label"], version)!), val);
        }

        if (obj.TryGetPropertyValue("call", out var callNode))
        {
            var callName = callNode!.GetValue<string>();
            var rawArgs = obj["args"] as JsonObject;
            if (isV10)
            {
                Dictionary<string, V10.DynamicValue>? args = null;
                if (rawArgs is not null)
                {
                    args = new Dictionary<string, V10.DynamicValue>(StringComparer.Ordinal);
                    foreach (var (k, v) in rawArgs)
                    {
                        args[k] = ToV10DynamicValue(BuildAst(v, version)!);
                    }
                }
                return new V10.FunctionCall(callName, args);
            }
            else
            {
                Dictionary<string, V09.DynamicValue>? args = null;
                if (rawArgs is not null)
                {
                    args = new Dictionary<string, V09.DynamicValue>(StringComparer.Ordinal);
                    foreach (var (k, v) in rawArgs)
                    {
                        args[k] = ToV09DynamicValue(BuildAst(v, version)!);
                    }
                }
                return new V09.FunctionCall(callName, args);
            }
        }

        if (obj.TryGetPropertyValue("component", out var compNode))
        {
            var compName = compNode!.GetValue<string>();
            return isV10
                ? BuildV10Component(compName, obj)
                : BuildV09Component(compName, obj);
        }

        var map = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (k, v) in obj)
        {
            map[k] = BuildAst(v, version);
        }
        return map;
    }

    private static object BuildAction(JsonObject spec, bool isV10)
    {
        var version = isV10 ? "v1.0" : "v0.9";
        if (spec.TryGetPropertyValue("event", out var eventNode))
        {
            if (eventNode is JsonValue jv && jv.TryGetValue<string>(out var eventName))
            {
                return isV10
                    ? V10.A2uiAction.FromEvent(new V10.ActionEvent(eventName))
                    : V09.A2uiAction.FromEvent(new V09.ActionEvent(eventName));
            }

            var eventObj = (JsonObject)eventNode!;
            var name = eventObj["name"]!.GetValue<string>();
            var rawCtx = eventObj["context"] as JsonObject;

            if (isV10)
            {
                Dictionary<string, V10.DynamicValue>? ctx = null;
                if (rawCtx is not null)
                {
                    ctx = new Dictionary<string, V10.DynamicValue>(StringComparer.Ordinal);
                    foreach (var (k, v) in rawCtx)
                    {
                        ctx[k] = ToV10DynamicValue(BuildAst(v, version)!);
                    }
                }
                return V10.A2uiAction.FromEvent(new V10.ActionEvent(name, ctx));
            }
            else
            {
                Dictionary<string, V09.DynamicValue>? ctx = null;
                if (rawCtx is not null)
                {
                    ctx = new Dictionary<string, V09.DynamicValue>(StringComparer.Ordinal);
                    foreach (var (k, v) in rawCtx)
                    {
                        ctx[k] = ToV09DynamicValue(BuildAst(v, version)!);
                    }
                }
                return V09.A2uiAction.FromEvent(new V09.ActionEvent(name, ctx));
            }
        }

        var fc = BuildAst(spec["functionCall"], version)!;
        return isV10
            ? V10.A2uiAction.FromFunctionCall((V10.FunctionCall)fc)
            : V09.A2uiAction.FromFunctionCall((V09.FunctionCall)fc);
    }

    private static ComponentBuilderNode BuildV09Component(string componentName, JsonObject obj)
    {
        string? id = obj["id"]?.GetValue<string>();
        double? weight = obj["weight"] is JsonNode w ? w.GetValue<double>() : null;
        V09.AccessibilityAttributes? acc = obj.TryGetPropertyValue("accessibility", out var an)
            ? (V09.AccessibilityAttributes?)BuildAst(an, "v0.9")
            : null;
        List<V09.CheckRule>? checks = obj.TryGetPropertyValue("checks", out var ch)
            ? ((List<object?>)BuildAst(ch, "v0.9")!).Cast<V09.CheckRule>().ToList()
            : null;

        return componentName switch
        {
            "Text" => new V09.Text(
                text: ToV09DynamicString(BuildAst(obj["text"], "v0.9")!),
                variant: ParseOptionalEnum<V09.TextVariant>(obj, "variant"),
                id: id,
                weight: weight,
                accessibility: acc),

            "Divider" => new V09.Divider(
                axis: ParseOptionalEnum<V09.DividerAxis>(obj, "axis"),
                id: id,
                weight: weight,
                accessibility: acc),

            "Card" => new V09.Card(
                child: (ComponentBuilderNode)BuildAst(obj["child"], "v0.9")!,
                id: id,
                weight: weight,
                accessibility: acc),

            "Column" => new V09.Column(
                children: ToV09ChildList(BuildAst(obj["children"], "v0.9")!),
                justify: ParseOptionalEnum<V09.FlexJustify>(obj, "justify"),
                align: ParseOptionalEnum<V09.FlexAlign>(obj, "align"),
                id: id,
                weight: weight,
                accessibility: acc),

            "Row" => new V09.Row(
                children: ToV09ChildList(BuildAst(obj["children"], "v0.9")!),
                justify: ParseOptionalEnum<V09.FlexJustify>(obj, "justify"),
                align: ParseOptionalEnum<V09.FlexAlign>(obj, "align"),
                id: id,
                weight: weight,
                accessibility: acc),

            "Icon" => new V09.Icon(
                name: ToV09IconName(BuildAst(obj["name"], "v0.9")!),
                id: id,
                weight: weight,
                accessibility: acc),

            "Button" => new V09.Button(
                child: (ComponentBuilderNode)BuildAst(obj["child"], "v0.9")!,
                action: (V09.A2uiAction)BuildAst(obj["action"], "v0.9")!,
                variant: ParseOptionalEnum<V09.ButtonVariant>(obj, "variant"),
                id: id,
                weight: weight,
                accessibility: acc,
                checks: checks),

            "TextField" => new V09.TextField(
                label: ToV09DynamicString(BuildAst(obj["label"], "v0.9")!),
                value: obj.TryGetPropertyValue("value", out var tfv) && tfv is not null
                    ? ToV09DynamicString(BuildAst(tfv, "v0.9")!)
                    : null,
                variant: ParseOptionalEnum<V09.TextFieldVariant>(obj, "variant"),
                validationRegexp: obj["validationRegexp"]?.GetValue<string>(),
                id: id,
                weight: weight,
                accessibility: acc,
                checks: checks),

            _ => throw new NotSupportedException($"Component '{componentName}' not mapped in v0.9 conformance harness."),
        };
    }

    private static ComponentBuilderNode BuildV10Component(string componentName, JsonObject obj)
    {
        string? id = obj["id"]?.GetValue<string>();
        double? weight = obj["weight"] is JsonNode w ? w.GetValue<double>() : null;
        string? catalogId = obj["catalogId"]?.GetValue<string>() ?? obj["@catalogId"]?.GetValue<string>();
        V10.AccessibilityAttributes? acc = obj.TryGetPropertyValue("accessibility", out var an) || obj.TryGetPropertyValue("@accessibility", out an)
            ? (V10.AccessibilityAttributes?)BuildAst(an, "v1.0")
            : null;
        List<V10.CheckRule>? checks = obj.TryGetPropertyValue("checks", out var ch) || obj.TryGetPropertyValue("@checks", out ch)
            ? ((List<object?>)BuildAst(ch, "v1.0")!).Cast<V10.CheckRule>().ToList()
            : null;

        return componentName switch
        {
            "Text" => new V10.Text(
                text: ToV10DynamicString(BuildAst(obj["text"], "v1.0")!),
                variant: ParseOptionalEnum<V10.TextVariant>(obj, "variant"),
                id: id,
                weight: weight,
                catalogId: catalogId,
                accessibility: acc),

            "Divider" => new V10.Divider(
                axis: ParseOptionalEnum<V10.DividerAxis>(obj, "axis"),
                id: id,
                weight: weight,
                catalogId: catalogId,
                accessibility: acc),

            "Card" => new V10.Card(
                child: (ComponentBuilderNode)BuildAst(obj["child"], "v1.0")!,
                id: id,
                weight: weight,
                catalogId: catalogId,
                accessibility: acc),

            "Column" => new V10.Column(
                children: ToV10ChildList(BuildAst(obj["children"], "v1.0")!),
                justify: ParseOptionalEnum<V10.FlexJustify>(obj, "justify"),
                align: ParseOptionalEnum<V10.FlexAlign>(obj, "align"),
                id: id,
                weight: weight,
                catalogId: catalogId,
                accessibility: acc),

            "Row" => new V10.Row(
                children: ToV10ChildList(BuildAst(obj["children"], "v1.0")!),
                justify: ParseOptionalEnum<V10.FlexJustify>(obj, "justify"),
                align: ParseOptionalEnum<V10.FlexAlign>(obj, "align"),
                id: id,
                weight: weight,
                catalogId: catalogId,
                accessibility: acc),

            "Icon" => new V10.Icon(
                name: ToV10IconName(BuildAst(obj["name"], "v1.0")!),
                id: id,
                weight: weight,
                catalogId: catalogId,
                accessibility: acc),

            "Button" => new V10.Button(
                child: (ComponentBuilderNode)BuildAst(obj["child"], "v1.0")!,
                action: (V10.A2uiAction)BuildAst(obj["action"], "v1.0")!,
                variant: ParseOptionalEnum<V10.ButtonVariant>(obj, "variant"),
                id: id,
                weight: weight,
                catalogId: catalogId,
                accessibility: acc,
                checks: checks),

            "TextField" => new V10.TextField(
                label: ToV10DynamicString(BuildAst(obj["label"], "v1.0")!),
                value: ToV10DynamicString(BuildAst(obj["value"], "v1.0")!),
                placeholder: obj.TryGetPropertyValue("placeholder", out var ph) && ph is not null
                    ? ToV10DynamicString(BuildAst(ph, "v1.0")!)
                    : null,
                variant: ParseOptionalEnum<V10.TextFieldVariant>(obj, "variant"),
                id: id,
                weight: weight,
                catalogId: catalogId,
                accessibility: acc,
                checks: checks),

            _ => throw new NotSupportedException($"Component '{componentName}' not mapped in v1.0 conformance harness."),
        };
    }

    // =========================================================================
    // Value Conversion Helpers
    // =========================================================================

    private static OpenEnum<TEnum>? ParseOptionalEnum<TEnum>(JsonObject obj, string key)
        where TEnum : struct, Enum
    {
        if (obj.TryGetPropertyValue(key, out var node) && node is not null)
        {
            return OpenEnum<TEnum>.Parse(node.GetValue<string>(), allowUnknown: false);
        }

        return null;
    }

    private static object UnwrapPrimitive(JsonNode node)
    {
        var jv = (JsonValue)node;
        return jv.GetValueKind() switch
        {
            JsonValueKind.String => jv.GetValue<string>(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number => jv.TryGetValue<long>(out var l) ? l : jv.GetValue<double>(),
            _ => throw new InvalidOperationException($"Unexpected JSON primitive: {node}"),
        };
    }

    private static V09.DynamicString ToV09DynamicString(object value) => value switch
    {
        string s => s,
        V09.DataBinding b => b,
        V09.FunctionCall f => f,
        _ => throw new InvalidOperationException($"Cannot convert {value.GetType().Name} to V09.DynamicString."),
    };

    private static V09.DynamicBoolean ToV09DynamicBoolean(object value) => value switch
    {
        bool b => b,
        V09.DataBinding db => db,
        V09.FunctionCall fc => fc,
        _ => throw new InvalidOperationException($"Cannot convert {value.GetType().Name} to V09.DynamicBoolean."),
    };

    private static V09.DynamicValue ToV09DynamicValue(object value) => value switch
    {
        string s => s,
        bool b => b,
        long l => l,
        double d => d,
        V09.DataBinding db => db,
        V09.FunctionCall fc => fc,
        _ => throw new InvalidOperationException($"Cannot convert {value.GetType().Name} to V09.DynamicValue."),
    };

    private static V09.ChildList ToV09ChildList(object value) => value switch
    {
        V09.DynamicChildList d => new V09.ChildList(d),
        List<object?> list => new V09.ChildList(list.Cast<ComponentBuilderNode>()),
        _ => throw new InvalidOperationException($"Cannot convert {value.GetType().Name} to V09.ChildList."),
    };

    private static V09.IconNameValue ToV09IconName(object value) => value switch
    {
        string s => new V09.IconNameValue(OpenEnum<V09.IconName>.Parse(s, allowUnknown: false)),
        V09.DataBinding b => b,
        V09.FunctionCall f => f,
        _ => throw new InvalidOperationException($"Cannot convert {value.GetType().Name} to V09.IconNameValue."),
    };

    private static V10.DynamicString ToV10DynamicString(object value) => value switch
    {
        string s => s,
        V10.DataBinding b => b,
        V10.FunctionCall f => f,
        _ => throw new InvalidOperationException($"Cannot convert {value.GetType().Name} to V10.DynamicString."),
    };

    private static V10.DynamicBoolean ToV10DynamicBoolean(object value) => value switch
    {
        bool b => b,
        V10.DataBinding db => db,
        V10.FunctionCall fc => fc,
        _ => throw new InvalidOperationException($"Cannot convert {value.GetType().Name} to V10.DynamicBoolean."),
    };

    private static V10.DynamicValue ToV10DynamicValue(object value) => value switch
    {
        string s => s,
        bool b => b,
        long l => l,
        double d => d,
        V10.DataBinding db => db,
        V10.FunctionCall fc => fc,
        _ => throw new InvalidOperationException($"Cannot convert {value.GetType().Name} to V10.DynamicValue."),
    };

    private static V10.ChildList ToV10ChildList(object value) => value switch
    {
        V10.DynamicChildList d => new V10.ChildList(d),
        List<object?> list => new V10.ChildList(list.Cast<ComponentBuilderNode>()),
        _ => throw new InvalidOperationException($"Cannot convert {value.GetType().Name} to V10.ChildList."),
    };

    private static V10.IconNameValue ToV10IconName(object value) => value switch
    {
        string s => new V10.IconNameValue(OpenEnum<V10.IconName>.Parse(s, allowUnknown: false)),
        V10.DataBinding b => b,
        V10.FunctionCall f => f,
        _ => throw new InvalidOperationException($"Cannot convert {value.GetType().Name} to V10.IconNameValue."),
    };

    // =========================================================================
    // Spec Validation (RendererState + Basic Catalog)
    // =========================================================================

    private static A2uiCatalog GetBasicCatalog(string suiteVersion) =>
        BasicCatalogCache.GetOrAdd(suiteVersion, static ver =>
        {
            var isV10 = string.Equals(ver, "v1.0", StringComparison.Ordinal);
            var a2uiVer = isV10 ? A2uiVersion.V10 : A2uiVersion.V091;
            var protoStr = isV10 ? "1.0" : "0.9.1";
            var basic = new BundledCatalogProvider(a2uiVer).Load();
            return A2uiCatalog.FromJson(
                (JsonObject)basic.ValidationSchema.DeepClone(),
                protocolVersion: protoStr,
                catalogId: basic.CatalogId);
        });

    private static void ValidatePayload(JsonArray payload, BuilderCase testCase)
    {
        var config = new ValidationConfig(
            allowDanglingReferences: testCase.Validation.AllowDanglingReferences,
            allowMissingRoot: testCase.Validation.AllowMissingRoot,
            allowOrphanComponents: testCase.Validation.AllowOrphanComponents);

        var catalog = GetBasicCatalog(testCase.Version);
        var hasCreate = payload
            .OfType<JsonObject>()
            .Any(m => m.ContainsKey("createSurface"));

        var messagesToValidate = new JsonArray();
        if (!hasCreate)
        {
            var envVer = string.Equals(testCase.Version, "v1.0", StringComparison.Ordinal) ? "1.0" : "v0.9";
            messagesToValidate.Add(new JsonObject
            {
                ["version"] = envVer,
                ["createSurface"] = new JsonObject
                {
                    ["surfaceId"] = testCase.SurfaceId,
                    ["catalogId"] = catalog.CatalogId,
                },
            });
        }

        foreach (var msg in payload)
        {
            messagesToValidate.Add(msg?.DeepClone());
        }

        var state = new RendererState([catalog]);
        state.Apply(messagesToValidate, config);
    }

    // =========================================================================
    // Suite & Golden Loading + Structural Comparison
    // =========================================================================

    private static IReadOnlyList<BuilderCase> LoadCases()
    {
        var fullPath = ConformanceTestHelper.ResolveConformancePath(SuiteRelativePath);
        var root = ConformanceTestHelper.LoadYamlNode(fullPath)?.AsObject()
            ?? throw new InvalidOperationException($"Failed to parse builder suite at '{fullPath}'.");

        var defaultVersion = root["version"]?.GetValue<string>() ?? "v0.9";
        var tests = root["tests"]?.AsArray()
            ?? throw new InvalidOperationException("Missing 'tests' array in builder.yaml.");

        var cases = new List<BuilderCase>(tests.Count);
        foreach (var rawNode in tests)
        {
            var raw = rawNode!.AsObject();
            var valObj = raw["validation"] as JsonObject;
            var validation = new ValidationProfile(
                AllowMissingRoot: ConformanceTestHelper.AsBool(valObj?["allow_missing_root"]),
                AllowOrphanComponents: ConformanceTestHelper.AsBool(valObj?["allow_orphan_components"]),
                AllowDanglingReferences: ConformanceTestHelper.AsBool(valObj?["allow_dangling_references"]));

            cases.Add(new BuilderCase(
                Id: raw["id"]!.GetValue<string>(),
                Description: raw["description"]!.GetValue<string>(),
                Golden: raw["golden"]!.GetValue<string>(),
                SurfaceId: raw["surface_id"]!.GetValue<string>(),
                Input: raw["input"]!,
                Version: raw["version"]?.GetValue<string>() ?? defaultVersion,
                RootId: raw["root_id"]?.GetValue<string>(),
                CatalogId: raw["catalog_id"]?.GetValue<string>(),
                DataModel: raw["data_model"] as JsonObject,
                Validation: validation));
        }

        return cases;
    }

    private static JsonArray LoadGolden(BuilderCase testCase)
    {
        var path = Path.Combine(
            ConformanceTestHelper.ConformanceDir,
            "agent",
            "builder",
            "golden",
            testCase.Golden.Replace('/', Path.DirectorySeparatorChar));
        var json = File.ReadAllText(path);
        return JsonNode.Parse(json)?.AsArray()
            ?? throw new InvalidOperationException($"Failed to parse golden JSON '{path}'.");
    }

    private static void AssertJsonEqual(JsonNode? expected, JsonNode? actual, string context)
    {
        if (!JsonNodesEqual(expected, actual))
        {
            var opts = new JsonSerializerOptions { WriteIndented = true };
            var expStr = expected?.ToJsonString(opts) ?? "null";
            var actStr = actual?.ToJsonString(opts) ?? "null";
            Assert.Fail($"{context}\nExpected:\n{expStr}\n\nActual:\n{actStr}");
        }
    }

    private static bool JsonNodesEqual(JsonNode? a, JsonNode? b)
    {
        if (a is null && b is null) return true;
        if (a is null || b is null) return false;

        if (a is JsonObject objA && b is JsonObject objB)
        {
            if (objA.Count != objB.Count) return false;
            foreach (var (key, valA) in objA)
            {
                if (!objB.TryGetPropertyValue(key, out var valB)) return false;
                if (!JsonNodesEqual(valA, valB)) return false;
            }
            return true;
        }

        if (a is JsonArray arrA && b is JsonArray arrB)
        {
            if (arrA.Count != arrB.Count) return false;
            for (var i = 0; i < arrA.Count; i++)
            {
                if (!JsonNodesEqual(arrA[i], arrB[i])) return false;
            }
            return true;
        }

        if (a is JsonValue vA && b is JsonValue vB)
        {
            if (vA.GetValueKind() == JsonValueKind.Number && vB.GetValueKind() == JsonValueKind.Number)
            {
                var dA = vA.TryGetValue<long>(out var lA) ? (double)lA : vA.GetValue<double>();
                var dB = vB.TryGetValue<long>(out var lB) ? (double)lB : vB.GetValue<double>();
                return dA.Equals(dB);
            }

            return JsonNode.DeepEquals(vA, vB);
        }

        return false;
    }

    private sealed record ValidationProfile(
        bool AllowMissingRoot = false,
        bool AllowOrphanComponents = false,
        bool AllowDanglingReferences = false);

    private sealed record BuilderCase(
        string Id,
        string Description,
        string Golden,
        string SurfaceId,
        JsonNode Input,
        string Version,
        string? RootId,
        string? CatalogId,
        JsonObject? DataModel,
        ValidationProfile Validation);
}
