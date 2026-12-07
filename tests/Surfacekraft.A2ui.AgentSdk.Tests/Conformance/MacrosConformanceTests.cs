using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Diagnostics;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Transformers.Macros;
using Surfacekraft.A2ui.AgentSdk.Utils;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

/// <summary>
/// Conformance and unit tests running <c>A2UI/conformance/agent/macros/macros.yaml</c>
/// against golden snapshots, error expectations, catalog synthesis, and renderer validation.
/// </summary>
public sealed class MacrosConformanceTests
{
    private const string SuitePath = "agent/macros/macros.yaml";
    private const string ProtocolVersionV091 = "0.9.1";

    private const string V10BasicCid = "https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json";
    private const string V09BasicCid = "https://a2ui.org/specification/v0_9/standard_catalog.json";
    private const string FooCid = "https://example.com/catalogs/foo/v1/catalog.json";
    private const string BarCid = "https://example.com/catalogs/bar/v1/catalog.json";
    private const string BrandCid = "https://example.com/brand.json";
    private const string BrandSurfaceCid = "https://example.com/brand_surface.json";
    private const string CatACid = "https://example.com/catalog_a.json";
    private const string CatBCid = "https://example.com/catalog_b.json";
    private const string BazMacrosCid = "https://example.com/catalogs/baz_macros.json";

    private static readonly HashSet<string> ExpectErrorKeys = new(StringComparer.Ordinal)
    {
        "category",
        "message",
    };

    private static readonly HashSet<string> MacroExpectKeys = new(StringComparer.Ordinal)
    {
        "absent_any_component_references",
        "absent_components",
        "absent_property_on_all_components",
        "any_component_references",
        "augmented_components",
        "catalog_id",
        "component_count",
        "component_properties",
        "component_types",
        "components",
        "create_surface_catalog_id",
        "has_any_component_discriminator",
        "has_any_function",
        "protocol_version",
    };

    private static readonly Lazy<SuiteData> LoadedSuite = new(LoadSuiteData);
    private static readonly ConcurrentDictionary<string, A2uiCatalog> BasicCatalogCache = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, A2uiCatalog> CustomCatalogCache = new(StringComparer.Ordinal);

    private static readonly IReadOnlyList<MacroDefinition> SuiteMacrosV09 = BuildV09SuiteMacros();
    private static readonly IReadOnlyList<MacroDefinition> SuiteMacrosV10 = BuildV10SuiteMacros();
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<MacroDefinition>> ScopedSuiteMacros = BuildScopedSuiteMacros();

    // =========================================================================
    // Conformance Test Data Sources
    // =========================================================================

    public static IEnumerable<object[]> GoldenCases() =>
        LoadedSuite.Value.Cases.Where(c => c.Golden is not null).Select(c => new object[] { c.Id });

    public static IEnumerable<object[]> ErrorCases() =>
        LoadedSuite.Value.Cases.Where(c => c.ExpectError is not null).Select(c => new object[] { c.Id });

    public static IEnumerable<object[]> ExpectCases() =>
        LoadedSuite.Value.Cases.Where(c => c.Expect is not null).Select(c => new object[] { c.Id });

    public static IEnumerable<object[]> PassthroughCases() =>
        LoadedSuite.Value.Cases.Where(c => string.Equals(c.Action, "transform_to_inference", StringComparison.Ordinal))
            .Select(c => new object[] { c.Id });

    // =========================================================================
    // Conformance Tests
    // =========================================================================

    [Theory]
    [MemberData(nameof(GoldenCases))]
    public void Golden_Expansion_Matches_Snapshot_And_Validates(string caseId)
    {
        var testCase = GetCase(caseId);
        var actual = Assert.IsType<List<JsonObject>>(RunCase(testCase));
        var expected = LoadGolden(testCase);

        var actualArr = new JsonArray(actual.Select(m => m.DeepClone()).ToArray());
        AssertJsonEqual(expected, actualArr, $"[{testCase.Id}] {testCase.Description}");

        ValidatePayload(actual, testCase);
    }

    [Theory]
    [MemberData(nameof(ErrorCases))]
    public void Error_Case_Throws_Expected_Category(string caseId)
    {
        var testCase = GetCase(caseId);
        Assert.NotNull(testCase.ExpectError);

        foreach (var kv in testCase.ExpectError!)
        {
            Assert.Contains(kv.Key, ExpectErrorKeys);
        }

        var category = testCase.ExpectError["category"]?.GetValue<string>()
            ?? throw new InvalidOperationException($"Missing category in {caseId}");
        var messagePattern = testCase.ExpectError["message"]?.GetValue<string>();

        Exception? caught = null;
        try
        {
            var result = RunCase(testCase);
            if (result is List<JsonObject> msgs && msgs.Count > 0)
            {
                ValidatePayload(msgs, testCase);
            }
        }
        catch (Exception ex)
        {
            caught = ex;
        }

        Assert.NotNull(caught);
        switch (category)
        {
            case "CatalogError":
                Assert.IsAssignableFrom<A2uiCatalogError>(caught);
                break;
            case "RecursionError":
                Assert.IsAssignableFrom<A2uiRecursionError>(caught);
                break;
            case "ValidationError":
                Assert.IsAssignableFrom<A2uiValidationError>(caught);
                break;
            default:
                throw new InvalidOperationException($"Unknown error category '{category}' in case '{caseId}'.");
        }

        if (!string.IsNullOrEmpty(messagePattern))
        {
            Assert.True(
                Regex.IsMatch(caught!.Message, messagePattern),
                $"[{caseId}] Expected error message to match /{messagePattern}/, got: {caught.Message}");
        }
    }

    [Theory]
    [MemberData(nameof(ExpectCases))]
    public void Expect_Case_Satisfies_Assertions(string caseId)
    {
        var testCase = GetCase(caseId);
        Assert.NotNull(testCase.Expect);

        foreach (var kv in testCase.Expect!)
        {
            Assert.Contains(kv.Key, MacroExpectKeys);
        }

        var result = RunCase(testCase);
        var expect = testCase.Expect!;

        if (result is List<JsonObject> messages)
        {
            var allComps = messages
                .Where(m => m["updateComponents"] is JsonObject)
                .SelectMany(m => m["updateComponents"]!["components"] as JsonArray ?? [])
                .OfType<JsonObject>()
                .ToList();

            if (expect.TryGetPropertyValue("create_surface_catalog_id", out var expectedCidNode))
            {
                var createMsgs = messages
                    .Where(m => m["createSurface"] is JsonObject)
                    .Select(m => (JsonObject)m["createSurface"]!)
                    .ToList();
                Assert.Single(createMsgs);
                Assert.Equal(expectedCidNode?.GetValue<string>(), createMsgs[0]["catalogId"]?.GetValue<string>());
            }

            if (expect.TryGetPropertyValue("components", out var expectedCompsNode) && expectedCompsNode is JsonArray expectedComps)
            {
                var actualCompsArr = new JsonArray(allComps.Select(c => c.DeepClone()).ToArray());
                AssertJsonEqual(expectedComps, actualCompsArr, $"[{caseId}] components mismatch");
            }

            if (expect.TryGetPropertyValue("component_types", out var expectedTypesNode) && expectedTypesNode is JsonArray expectedTypes)
            {
                var actualTypes = allComps.Select(c => c["component"]?.GetValue<string>()).ToList();
                var expectedTypeList = expectedTypes.Select(t => t?.GetValue<string>()).ToList();
                Assert.Equal(expectedTypeList, actualTypes);
            }

            if (expect.TryGetPropertyValue("absent_property_on_all_components", out var absentPropNode))
            {
                var prop = absentPropNode!.GetValue<string>();
                Assert.All(allComps, c => Assert.False(c.ContainsKey(prop), $"Expected '{prop}' absent on component '{c["id"]}'"));
            }

            ValidatePayload(messages, testCase);
            return;
        }

        var catalog = Assert.IsType<A2uiCatalog>(result);
        var catalogJson = catalog.ToJson();

        if (expect.TryGetPropertyValue("catalog_id", out var cidExpect))
        {
            var expectedCid = cidExpect?.GetValue<string>();
            Assert.Equal(expectedCid, catalog.CatalogId);
            Assert.Equal(expectedCid, catalogJson["catalogId"]?.GetValue<string>());
        }

        if (expect.TryGetPropertyValue("component_count", out var countExpect))
        {
            var expectedCount = checked((int)countExpect!.GetValue<long>());
            var compsObj = catalogJson["components"] as JsonObject ?? new JsonObject();
            Assert.Equal(expectedCount, compsObj.Count);
        }

        if (expect.TryGetPropertyValue("has_any_component_discriminator", out var discExpect))
        {
            var disc = catalogJson["$defs"]?["anyComponent"]?["discriminator"] as JsonObject;
            if (discExpect!.GetValue<bool>())
            {
                Assert.NotNull(disc);
                Assert.Equal("component", disc!["propertyName"]?.GetValue<string>());
            }
            else
            {
                Assert.Null(disc);
            }
        }

        if (expect.TryGetPropertyValue("has_any_function", out var fnExpect))
        {
            var defs = catalogJson["$defs"] as JsonObject ?? new JsonObject();
            Assert.Equal(fnExpect!.GetValue<bool>(), defs.ContainsKey("anyFunction"));
        }

        if (expect.TryGetPropertyValue("augmented_components", out var augNode) && augNode is JsonArray augArr)
        {
            var comps = catalog.ValidationSchema["components"] as JsonObject ?? new JsonObject();
            foreach (var item in augArr)
            {
                var compName = item!.GetValue<string>();
                Assert.True(comps.ContainsKey(compName), $"[{caseId}] Expected '{compName}' in synthesized catalog components.");
            }
        }

        if (expect.TryGetPropertyValue("absent_components", out var absentNode) && absentNode is JsonArray absentArr)
        {
            var comps = catalog.ValidationSchema["components"] as JsonObject ?? new JsonObject();
            foreach (var item in absentArr)
            {
                var compName = item!.GetValue<string>();
                Assert.False(comps.ContainsKey(compName), $"[{caseId}] Expected '{compName}' absent from catalog components.");
            }
        }

        if (expect.TryGetPropertyValue("any_component_references", out var refsNode) && refsNode is JsonArray refsArr)
        {
            var oneOf = catalog.ValidationSchema["$defs"]?["anyComponent"]?["oneOf"] as JsonArray ?? new JsonArray();
            var refTargets = oneOf.OfType<JsonObject>().Select(r => r["$ref"]?.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
            foreach (var item in refsArr)
            {
                var expectedRef = item!.GetValue<string>();
                Assert.Contains(expectedRef, refTargets);
            }
        }

        if (expect.TryGetPropertyValue("absent_any_component_references", out var absentRefsNode) && absentRefsNode is JsonArray absentRefsArr)
        {
            var oneOf = catalog.ValidationSchema["$defs"]?["anyComponent"]?["oneOf"] as JsonArray ?? new JsonArray();
            var refTargets = oneOf.OfType<JsonObject>().Select(r => r["$ref"]?.GetValue<string>() ?? string.Empty).ToList();
            foreach (var item in absentRefsArr)
            {
                var name = item!.GetValue<string>();
                Assert.DoesNotContain(refTargets, r => r.EndsWith($"/{name}", StringComparison.Ordinal));
            }
        }

        if (expect.TryGetPropertyValue("component_properties", out var propsNode) && propsNode is JsonObject propsObj)
        {
            var components = catalogJson["components"] as JsonObject ?? new JsonObject();
            foreach (var (compName, expectedPropsNode) in propsObj)
            {
                Assert.True(components.ContainsKey(compName), $"[{caseId}] Component '{compName}' not found in catalog.");
                var actualProps = components[compName]?["properties"] as JsonObject ?? new JsonObject();
                var expectedProps = (JsonObject)expectedPropsNode!;
                foreach (var (propName, propSchemaNode) in expectedProps)
                {
                    Assert.True(actualProps.ContainsKey(propName), $"[{caseId}] Property '{propName}' missing from '{compName}'.");
                    var actualPropSchema = (JsonObject)actualProps[propName]!;
                    var expectedPropSchema = (JsonObject)propSchemaNode!;
                    foreach (var (k, v) in expectedPropSchema)
                    {
                        AssertJsonEqual(v, actualPropSchema[k], $"[{caseId}] {compName}.properties.{propName}.{k}");
                    }
                }
            }
        }

        if (expect.TryGetPropertyValue("protocol_version", out var pvExpect))
        {
            var expectedPv = pvExpect?.GetValue<string>();
            Assert.Equal(expectedPv, catalog.ProtocolVersion);
            if (string.Equals(expectedPv, "1.0", StringComparison.Ordinal) &&
                string.Equals(testCase.Action, "to_catalog", StringComparison.Ordinal))
            {
                // Round-trip through A2uiCatalog.FromJson to validate v1.0 catalog document shape.
                var parsed = A2uiCatalog.FromJson(catalogJson, protocolVersion: "1.0", catalogId: catalog.CatalogId);
                Assert.Equal(catalog.CatalogId, parsed.CatalogId);
            }
        }
    }

    [Theory]
    [MemberData(nameof(PassthroughCases))]
    public void Reverse_Passthrough_Returns_Messages_Untouched(string caseId)
    {
        var testCase = GetCase(caseId);
        var result = Assert.IsType<List<JsonObject>>(RunCase(testCase));
        Assert.Single(result);
        var actualComps = result[0]["updateComponents"]?["components"] as JsonArray;
        var expectedComps = new JsonArray { testCase.Input?.DeepClone() };
        AssertJsonEqual(expectedComps, actualComps, $"[{caseId}] transform_to_inference passthrough");
    }

    [Fact]
    public void Suite_Covers_Every_Golden_File_And_Case()
    {
        var goldenDir = Path.Combine(ConformanceTestHelper.ConformanceDir, "agent", "macros", "golden");
        var onDisk = Directory.GetFiles(goldenDir, "*.json", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(goldenDir, p).Replace('\\', '/'))
            .ToHashSet(StringComparer.Ordinal);

        var cases = LoadedSuite.Value.Cases;
        var declaredGoldens = cases.Where(c => c.Golden is not null).Select(c => c.Golden!).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(onDisk, declaredGoldens);

        var allIds = cases.Select(c => c.Id).ToList();
        Assert.Equal(allIds.Count, allIds.Distinct(StringComparer.Ordinal).Count());

        var covered = cases
            .Where(c => c.Golden is not null ||
                        c.ExpectError is not null ||
                        c.Expect is not null ||
                        string.Equals(c.Action, "transform_to_inference", StringComparison.Ordinal))
            .Select(c => c.Id)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(allIds.ToHashSet(StringComparer.Ordinal), covered);
    }

    // =========================================================================
    // Additional SDK Unit Tests (Attributes, Adapter, Diagnostics)
    // =========================================================================

    [A2uiMacro(Name = "GreetingCard", Description = "Simple greeting card macro")]
    private static MacroNode BuildGreetingCard(string name, string subtitle = "Welcome") =>
        V10Card(V10Column(
            V10Text($"Hello, {name}!", "h2"),
            V10Text(subtitle, "caption")));

    [Fact]
    public void FromMethod_And_CatalogTransformerAdapter_Expand_And_Synthesize()
    {
        var macroDef = MacroDefinition.FromMethod(
            typeof(MacrosConformanceTests).GetMethod(nameof(BuildGreetingCard), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!,
            targetVersion: MacroVersionFamily.V10);
        macroDef.Name.Should().Be("GreetingCard");
        macroDef.Description.Should().Be("Simple greeting card macro");
        macroDef.Parameters.Should().HaveCount(2);
        macroDef.Parameters[0].Required.Should().BeTrue();
        macroDef.Parameters[1].Required.Should().BeFalse();

        var basicV10 = new BundledCatalogProvider(A2uiVersion.V10).Load();
        var expander = new MacroExpander([macroDef], baseCatalogs: [basicV10]);
        var transformer = expander.AsCatalogTransformer();
        var augmented = transformer.Transform(basicV10);
        augmented.Components.Should().ContainKey("GreetingCard");

        var messages = new List<JsonObject>
        {
            new()
            {
                ["version"] = "1.0",
                ["createSurface"] = new JsonObject
                {
                    ["surfaceId"] = "s1",
                    ["catalogId"] = V10BasicCid,
                },
            },
            new()
            {
                ["version"] = "1.0",
                ["updateComponents"] = new JsonObject
                {
                    ["surfaceId"] = "s1",
                    ["components"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["id"] = "root",
                            ["component"] = "GreetingCard",
                            ["name"] = "Alex",
                        },
                    },
                },
            },
        };

        var expanded = expander.TransformToTransport(messages);
        var comps = expanded[1]["updateComponents"]!["components"]!.AsArray();
        comps.Select(c => c!["component"]!.GetValue<string>()).Should().Equal("Text", "Text", "Column", "Card");
        comps[0]!["text"]!.GetValue<string>().Should().Be("Hello, Alex!");
        comps[1]!["text"]!.GetValue<string>().Should().Be("Welcome");
    }

    [Fact]
    public void MacroExpander_Emits_Activities_Metrics_And_Logs()
    {
        using var testRoot = new Activity("macro-diagnostics-test").Start();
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
        meterListener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
        {
            if (Activity.Current?.TraceId != traceId) return;
            var map = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var tag in tags) map[tag.Key] = tag.Value;
            longMetrics.Enqueue((instrument.Name, value, map));
        });
        meterListener.SetMeasurementEventCallback<double>((instrument, value, tags, _) =>
        {
            if (Activity.Current?.TraceId != traceId) return;
            var map = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var tag in tags) map[tag.Key] = tag.Value;
            doubleMetrics.Enqueue((instrument.Name, value, map));
        });
        meterListener.Start();

        var logs = new ConcurrentQueue<(LogLevel Level, EventId EventId, string Message)>();
        using var loggerFactory = new RecordingLoggerFactory(logs);

        var macroDef = MacroDefinition.FromMethod(
            typeof(MacrosConformanceTests).GetMethod(nameof(BuildGreetingCard), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!);
        var basicV10 = new BundledCatalogProvider(A2uiVersion.V10).Load();
        var expander = new MacroExpander([macroDef], baseCatalogs: [basicV10], loggerFactory: loggerFactory);

        var messages = new List<JsonObject>
        {
            new()
            {
                ["version"] = "1.0",
                ["createSurface"] = new JsonObject
                {
                    ["surfaceId"] = "diag-surface",
                    ["catalogId"] = V10BasicCid,
                },
            },
            new()
            {
                ["version"] = "1.0",
                ["updateComponents"] = new JsonObject
                {
                    ["surfaceId"] = "diag-surface",
                    ["components"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["id"] = "root",
                            ["component"] = "GreetingCard",
                            ["name"] = "Telemetry",
                        },
                        new JsonObject
                        {
                            ["id"] = "bad_card",
                            ["component"] = "GreetingCard",
                            ["unknownParam"] = 123,
                        },
                    },
                },
            },
        };

        var expanded = expander.TransformToTransport(messages);
        expanded.Should().HaveCount(2);

        activities.Should().Contain(a => a.OperationName == "a2ui.macro.expand");
        longMetrics.Should().Contain(m =>
            m.Name == "a2ui.macro.expansions" &&
            Equals(m.Tags["a2ui.macro.name"], "GreetingCard") &&
            Equals(m.Tags["a2ui.result"], "ok"));
        longMetrics.Should().Contain(m =>
            m.Name == "a2ui.macro.expansions" &&
            Equals(m.Tags["a2ui.macro.name"], "GreetingCard") &&
            Equals(m.Tags["a2ui.result"], "error"));
        doubleMetrics.Should().Contain(m => m.Name == "a2ui.macro.duration");
        logs.Should().Contain(l => l.EventId.Id == 1011);
        logs.Should().Contain(l => l.EventId.Id == 1012 && l.Level == LogLevel.Warning);
    }

    // =========================================================================
    // Suite Execution & Validation Harness
    // =========================================================================

    private static CaseRecord GetCase(string id) =>
        LoadedSuite.Value.Cases.First(c => string.Equals(c.Id, id, StringComparison.Ordinal));

    private static object RunCase(CaseRecord testCase)
    {
        if (string.Equals(testCase.Action, "to_catalog", StringComparison.Ordinal))
        {
            var expander = BuildExpander(testCase);
            return expander.ToCatalog();
        }

        if (string.Equals(testCase.Action, "transform_catalog", StringComparison.Ordinal))
        {
            var expander = BuildExpander(testCase);
            expander.TransformToInferenceCatalog(GetBasicCatalog(CaseCatalogVersion(testCase)));
            return new List<JsonObject>();
        }

        if (string.Equals(testCase.Action, "transform_to_inference_catalog", StringComparison.Ordinal))
        {
            var expander = BuildExpander(testCase);
            return expander.TransformToInferenceCatalog(GetBasicCatalog(CaseCatalogVersion(testCase)));
        }

        if (string.Equals(testCase.Action, "transform_to_inference", StringComparison.Ordinal))
        {
            var rawComps = testCase.Input is JsonArray arr
                ? (JsonArray)arr.DeepClone()
                : new JsonArray { testCase.Input?.DeepClone() };
            var msg = new JsonObject
            {
                ["version"] = testCase.EnvelopeVersion ?? "v0.9",
                ["updateComponents"] = new JsonObject
                {
                    ["surfaceId"] = testCase.SurfaceId,
                    ["components"] = rawComps,
                },
            };
            var expander = BuildExpander(testCase);
            return expander.TransformToInference([msg]).ToList();
        }

        List<JsonObject> rawMessages;
        if (testCase.Messages is not null)
        {
            rawMessages = testCase.Messages.Select(m => (JsonObject)m.DeepClone()).ToList();
        }
        else
        {
            var versionStr = testCase.EnvelopeVersion ?? "v0.9";
            var rawComps = testCase.Input is JsonArray arr
                ? (JsonArray)arr.DeepClone()
                : new JsonArray { testCase.Input?.DeepClone() };

            if (!string.IsNullOrEmpty(testCase.CatalogId))
            {
                rawMessages =
                [
                    new JsonObject
                    {
                        ["version"] = versionStr,
                        ["createSurface"] = new JsonObject
                        {
                            ["surfaceId"] = testCase.SurfaceId,
                            ["catalogId"] = testCase.CatalogId,
                        },
                    },
                    new JsonObject
                    {
                        ["version"] = versionStr,
                        ["updateComponents"] = new JsonObject
                        {
                            ["surfaceId"] = testCase.SurfaceId,
                            ["components"] = rawComps,
                        },
                    },
                ];
            }
            else
            {
                rawMessages =
                [
                    new JsonObject
                    {
                        ["version"] = versionStr,
                        ["updateComponents"] = new JsonObject
                        {
                            ["surfaceId"] = testCase.SurfaceId,
                            ["components"] = rawComps,
                        },
                    },
                ];
            }
        }

        var exp = BuildExpander(testCase);
        return exp.TransformToTransport(rawMessages, surfaceCatalogs: testCase.SurfaceCatalogs).ToList();
    }

    private static MacroExpander BuildExpander(CaseRecord testCase)
    {
        var macros = SelectMacros(testCase);
        var expCid = testCase.ExpanderCatalogId
            ?? (testCase.ExpanderScoped ? testCase.MacroCatalogId : null);
        var defaultVer = CaseCatalogVersion(testCase);
        List<A2uiCatalog>? baseCatalogs = testCase.BaseCatalogs is not null
            ? testCase.BaseCatalogs.Select(cid => ResolveCatalog(cid, defaultVer)).ToList()
            : null;
        var onError = string.Equals(testCase.OnError, "raise", StringComparison.Ordinal)
            ? MacroErrorPolicy.Raise
            : MacroErrorPolicy.Passthrough;

        return new MacroExpander(
            macros: macros,
            passthroughComponents: testCase.PassthroughComponents,
            catalogId: expCid,
            baseCatalogs: baseCatalogs,
            protocolVersion: testCase.ExpanderProtocolVersion,
            onError: onError);
    }

    private static IReadOnlyList<MacroDefinition> SelectMacros(CaseRecord testCase)
    {
        if (testCase.EmptyMacros)
        {
            return [];
        }

        if (!string.IsNullOrEmpty(testCase.CollidingMacro))
        {
            var isV10 = string.Equals(CaseMacroVersion(testCase), "1.0", StringComparison.Ordinal);
            return
            [
                new MacroDefinition(
                    name: testCase.CollidingMacro!,
                    expand: _ => isV10 ? V10Card(V10Text("colliding")) : V09Card(V09Text("colliding")),
                    parameters: [],
                    targetVersion: isV10 ? MacroVersionFamily.V10 : MacroVersionFamily.V09),
            ];
        }

        if (!string.IsNullOrEmpty(testCase.MacroCatalogId))
        {
            if (!ScopedSuiteMacros.TryGetValue(testCase.MacroCatalogId!, out var scoped))
            {
                throw new KeyNotFoundException($"No scoped macros registered for catalog_id='{testCase.MacroCatalogId}'.");
            }

            return scoped;
        }

        return string.Equals(CaseMacroVersion(testCase), "1.0", StringComparison.Ordinal)
            ? SuiteMacrosV10
            : SuiteMacrosV09;
    }

    private static string CaseCatalogVersion(CaseRecord testCase) =>
        !string.IsNullOrEmpty(testCase.EnvelopeVersion) &&
        MacroProtocolHelpers.ToVersionNumber(testCase.EnvelopeVersion!) == "1.0"
            ? "1.0"
            : ProtocolVersionV091;

    private static string CaseMacroVersion(CaseRecord testCase)
    {
        var raw = testCase.MacroVersion ?? testCase.EnvelopeVersion;
        return !string.IsNullOrEmpty(raw) && MacroProtocolHelpers.ToVersionNumber(raw!) == "1.0"
            ? "1.0"
            : ProtocolVersionV091;
    }

    private static A2uiCatalog GetBasicCatalog(string version) =>
        BasicCatalogCache.GetOrAdd(version, static ver =>
        {
            var a2uiVer = ConformanceTestHelper.ParseVersion(ver);
            var basic = new BundledCatalogProvider(a2uiVer).Load();
            return A2uiCatalog.FromJson(
                (JsonObject)basic.ValidationSchema.DeepClone(),
                protocolVersion: ver,
                catalogId: basic.CatalogId);
        });

    private static A2uiCatalog ResolveCatalog(string catalogId, string defaultVersion)
    {
        if (LoadedSuite.Value.CustomCatalogs.TryGetValue(catalogId, out var rawSchema))
        {
            return CustomCatalogCache.GetOrAdd(catalogId, _ =>
            {
                var clone = (JsonObject)rawSchema.DeepClone();
                var ver = clone["protocolVersion"]?.GetValue<string>() ?? defaultVersion;
                return A2uiCatalog.FromJson(clone, protocolVersion: ver, catalogId: catalogId);
            });
        }

        if (string.Equals(catalogId, V10BasicCid, StringComparison.Ordinal))
        {
            return GetBasicCatalog("1.0");
        }

        if (string.Equals(catalogId, V09BasicCid, StringComparison.Ordinal))
        {
            return GetBasicCatalog(ProtocolVersionV091);
        }

        var baseCat = GetBasicCatalog(defaultVersion);
        if (string.Equals(catalogId, baseCat.CatalogId, StringComparison.Ordinal))
        {
            return baseCat;
        }

        var aliasedJson = (JsonObject)baseCat.ValidationSchema.DeepClone();
        aliasedJson["catalogId"] = catalogId;
        return A2uiCatalog.FromJson(aliasedJson, protocolVersion: defaultVersion, catalogId: catalogId);
    }

    private static void ValidatePayload(List<JsonObject> payload, CaseRecord testCase)
    {
        if (testCase.Validation.SkipRendererValidation)
        {
            return;
        }

        var config = new ValidationConfig(
            allowDanglingReferences: testCase.Validation.AllowDanglingReferences,
            allowMissingRoot: testCase.Validation.AllowMissingRoot,
            allowOrphanComponents: testCase.Validation.AllowOrphanComponents);

        var hasCreate = payload.Any(m => m.ContainsKey("createSurface"));
        var version = CaseCatalogVersion(testCase);

        List<A2uiCatalog> catalogs;
        if (testCase.ValidationCatalogs is { Count: > 0 })
        {
            catalogs = testCase.ValidationCatalogs.Select(cid => ResolveCatalog(cid, version)).ToList();
        }
        else
        {
            catalogs = [GetBasicCatalog(version)];
            if (!string.IsNullOrEmpty(testCase.CatalogId) &&
                !string.Equals(testCase.CatalogId, catalogs[0].CatalogId, StringComparison.Ordinal))
            {
                catalogs.Add(ResolveCatalog(testCase.CatalogId!, version));
            }
        }

        var messagesToValidate = new JsonArray();
        if (!hasCreate)
        {
            var versionStr = testCase.EnvelopeVersion ?? (version == "1.0" ? "1.0" : "v0.9");
            string? defaultCatalogId = catalogs[0].CatalogId;
            if (testCase.SurfaceCatalogs is not null &&
                testCase.SurfaceCatalogs.TryGetValue(testCase.SurfaceId, out var seededCid))
            {
                defaultCatalogId = seededCid;
                if (seededCid is not null && !catalogs.Any(c => string.Equals(c.CatalogId, seededCid, StringComparison.Ordinal)))
                {
                    catalogs.Add(ResolveCatalog(seededCid, version));
                }
            }

            var createBody = new JsonObject { ["surfaceId"] = testCase.SurfaceId };
            if (defaultCatalogId is not null)
            {
                createBody["catalogId"] = defaultCatalogId;
            }

            messagesToValidate.Add(new JsonObject
            {
                ["version"] = versionStr,
                ["createSurface"] = createBody,
            });
        }

        foreach (var msg in payload)
        {
            messagesToValidate.Add(msg.DeepClone());
        }

        var state = new RendererState(catalogs);
        state.Apply(messagesToValidate, config);
    }

    private static JsonArray LoadGolden(CaseRecord testCase)
    {
        var path = Path.Combine(
            ConformanceTestHelper.ConformanceDir,
            "agent",
            "macros",
            "golden",
            testCase.Golden!.Replace('/', Path.DirectorySeparatorChar));
        var json = File.ReadAllText(path);
        return JsonNode.Parse(json)?.AsArray()
            ?? throw new InvalidOperationException($"Failed to parse golden JSON '{path}'.");
    }

    // =========================================================================
    // Deep JSON Structural Comparison (handles int vs double like 2 vs 2.0)
    // =========================================================================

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
            foreach (var (k, vA) in objA)
            {
                if (!objB.TryGetPropertyValue(k, out var vB) || !JsonNodesEqual(vA, vB))
                {
                    return false;
                }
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

        if (a is JsonValue valA && b is JsonValue valB)
        {
            var elA = JsonDocument.Parse(valA.ToJsonString()).RootElement;
            var elB = JsonDocument.Parse(valB.ToJsonString()).RootElement;
            if (elA.ValueKind == JsonValueKind.Number && elB.ValueKind == JsonValueKind.Number)
            {
                return elA.GetDouble() == elB.GetDouble();
            }

            if (elA.ValueKind != elB.ValueKind) return false;
            return elA.ToString() == elB.ToString();
        }

        return false;
    }

    // =========================================================================
    // Reference Builder Helpers (matching Python a2ui.builder.v0_9 / v1_0)
    // =========================================================================

    private static MacroNode V09Card(MacroNode child, string? id = null) =>
        new("Card", new Dictionary<string, object?> { ["child"] = child }, id: id, protocolFamily: MacroVersionFamily.V09);

    private static MacroNode V09Row(params MacroNode[] children) =>
        new("Row", new Dictionary<string, object?>
        {
            ["children"] = children.ToList(),
            ["justify"] = "start",
            ["align"] = "stretch",
        }, protocolFamily: MacroVersionFamily.V09);

    private static MacroNode V09Column(params MacroNode[] children) =>
        new("Column", new Dictionary<string, object?>
        {
            ["children"] = children.ToList(),
            ["justify"] = "start",
            ["align"] = "stretch",
        }, protocolFamily: MacroVersionFamily.V09);

    private static MacroNode V09Text(object? text, string variant = "body") =>
        new("Text", new Dictionary<string, object?>
        {
            ["text"] = text,
            ["variant"] = variant,
        }, protocolFamily: MacroVersionFamily.V09);

    private static MacroNode V09Button(MacroNode child, object? action, string variant = "primary") =>
        new("Button", new Dictionary<string, object?>
        {
            ["child"] = child,
            ["variant"] = variant,
            ["action"] = action,
        }, protocolFamily: MacroVersionFamily.V09);

    private static MacroNode V10Card(
        MacroNode child,
        string? catalogId = null,
        JsonObject? accessibility = null,
        JsonObject? metadata = null,
        double? weight = null)
    {
        var props = new Dictionary<string, object?> { ["child"] = child };
        if (weight.HasValue)
        {
            props["weight"] = weight.Value;
        }

        return MacroNode.Create(
            "Card",
            props,
            catalogId: catalogId,
            protocolFamily: MacroVersionFamily.V10,
            accessibility: accessibility,
            metadata: metadata);
    }

    private static MacroNode V10Row(params MacroNode[] children) =>
        new("Row", new Dictionary<string, object?>
        {
            ["children"] = children.ToList(),
            ["justify"] = "start",
            ["align"] = "stretch",
        }, protocolFamily: MacroVersionFamily.V10);

    private static MacroNode V10Column(params MacroNode[] children) =>
        new("Column", new Dictionary<string, object?>
        {
            ["children"] = children.ToList(),
            ["justify"] = "start",
            ["align"] = "stretch",
        }, protocolFamily: MacroVersionFamily.V10);

    private static MacroNode V10Text(object? text, string variant = "body", string? catalogId = null) =>
        new("Text", new Dictionary<string, object?>
        {
            ["text"] = text,
            ["variant"] = variant,
        }, catalogId: catalogId, protocolFamily: MacroVersionFamily.V10);

    private static MacroNode V10Button(MacroNode child, object? action, string variant = "primary") =>
        new("Button", new Dictionary<string, object?>
        {
            ["child"] = child,
            ["variant"] = variant,
            ["action"] = action,
        }, protocolFamily: MacroVersionFamily.V10);

    private static MacroNode V10TextField(object? label, object? value, object? placeholder, JsonArray? checks) =>
        MacroNode.Create("TextField", new Dictionary<string, object?>
        {
            ["label"] = label,
            ["value"] = value,
            ["placeholder"] = placeholder,
            ["variant"] = "shortText",
        }, protocolFamily: MacroVersionFamily.V10, checks: checks);

    private static MacroNode V10List(object? children) =>
        new("List", new Dictionary<string, object?>
        {
            ["children"] = children,
            ["direction"] = "vertical",
            ["align"] = "stretch",
        }, protocolFamily: MacroVersionFamily.V10);

    // =========================================================================
    // Reference Suite Macro Sets (mirroring Python macro_suite.py)
    // =========================================================================

    private static IReadOnlyList<MacroDefinition> BuildV09SuiteMacros()
    {
        MacroNode BuildStatusBadge(string status, string title) =>
            V09Card(V09Row(
                V09Text(status.ToUpperInvariant(), "caption"),
                V09Text(title, "h3")));

        return
        [
            new MacroDefinition(
                "StatusBadge",
                ctx => BuildStatusBadge(ctx.GetString("status"), ctx.GetString("title")),
                [
                    new MacroParameter("status", MacroParameterKind.String),
                    new MacroParameter("title", MacroParameterKind.String),
                ],
                "Status badge with uppercase status and title.",
                MacroVersionFamily.V09),

            new MacroDefinition(
                "SlotContainer",
                ctx => V09Card(V09Column(
                    V09Text(ctx.GetString("title"), "h2"),
                    ctx.GetChild("content"))),
                [
                    new MacroParameter("title", MacroParameterKind.String),
                    new MacroParameter("content", MacroParameterKind.Component),
                ],
                "Container accepting an external child slot.",
                MacroVersionFamily.V09),

            new MacroDefinition(
                "MultiSlotContainer",
                ctx =>
                {
                    var children = new List<MacroNode> { V09Text(ctx.GetString("header"), "h2") };
                    children.AddRange(ctx.GetChildren("items"));
                    return V09Card(V09Column(children.ToArray()));
                },
                [
                    new MacroParameter("header", MacroParameterKind.String),
                    new MacroParameter("items", MacroParameterKind.ComponentList),
                ],
                "Container accepting a list of child slots.",
                MacroVersionFamily.V09),

            new MacroDefinition(
                "ActionButton",
                ctx => V09Button(V09Text(ctx.GetString("label")), ctx.GetAction("action")),
                [
                    new MacroParameter("label", MacroParameterKind.String),
                    new MacroParameter("action", MacroParameterKind.Action),
                ],
                "Button with coerced action.",
                MacroVersionFamily.V09),

            new MacroDefinition(
                "BoundMetric",
                ctx => V09Card(V09Column(
                    V09Text(ctx.GetString("label"), "caption"),
                    V09Text(ctx.Get("value"), "h1"))),
                [
                    new MacroParameter("label", MacroParameterKind.String),
                    new MacroParameter("value", MacroParameterKind.DynamicString),
                ],
                "Metric card displaying a dynamic value.",
                MacroVersionFamily.V09),

            new MacroDefinition(
                "ConfigCard",
                ctx => V09Card(V09Column(
                    V09Text(ctx.GetString("name"), "h2"),
                    V09Text($"Port: {ctx.GetInt64("port")}", "body"),
                    V09Text($"Active: {(ctx.GetBool("active") ? "true" : "false")}", "body"))),
                [
                    new MacroParameter("name", MacroParameterKind.String),
                    new MacroParameter("port", MacroParameterKind.Integer),
                    new MacroParameter("active", MacroParameterKind.Boolean),
                ],
                "Configuration card displaying primitives and metadata.",
                MacroVersionFamily.V09),

            new MacroDefinition(
                "NestedMacroCard",
                ctx =>
                {
                    var title = ctx.GetString("title");
                    var status = ctx.GetString("status");
                    return V09Card(V09Column(
                        V09Text(title, "h1"),
                        BuildStatusBadge(status, $"{title} Status")));
                },
                [
                    new MacroParameter("title", MacroParameterKind.String),
                    new MacroParameter("status", MacroParameterKind.String),
                ],
                "Macro composing another macro.",
                MacroVersionFamily.V09),

            new MacroDefinition(
                "RecursiveCard",
                ctx => V09Card(new MacroNode(
                    "RecursiveCard",
                    new Dictionary<string, object?> { ["title"] = ctx.GetString("title") },
                    protocolFamily: MacroVersionFamily.V09)),
                [new MacroParameter("title", MacroParameterKind.String)],
                "Macro composing itself recursively.",
                MacroVersionFamily.V09),

            new MacroDefinition(
                "ComplexCard",
                ctx => V09Card(V09Text(ctx.GetString("title"))),
                [
                    new MacroParameter("title", MacroParameterKind.String),
                    new MacroParameter("dynamic_title", MacroParameterKind.DynamicString),
                    new MacroParameter("metric", MacroParameterKind.DynamicNumber),
                    new MacroParameter("is_active", MacroParameterKind.DynamicBoolean),
                    new MacroParameter("tags", MacroParameterKind.DynamicStringList),
                    new MacroParameter("anything", MacroParameterKind.DynamicValue),
                    new MacroParameter("on_click", MacroParameterKind.Action),
                    new MacroParameter("checks", MacroParameterKind.CheckRuleList),
                    new MacroParameter("accessibility", MacroParameterKind.Accessibility),
                    new MacroParameter("footer", MacroParameterKind.Component),
                    new MacroParameter("items", MacroParameterKind.ComponentList),
                    new MacroParameter("theme", MacroParameterKind.Enum, EnumValues: ["primary", "secondary"]),
                ],
                "Card testing protocol common types in macro parameter schemas.",
                MacroVersionFamily.V09),
        ];
    }

    private static IReadOnlyList<MacroDefinition> BuildV10SuiteMacros()
    {
        MacroNode BuildStatusBadge(string status, string title) =>
            V10Card(V10Row(
                V10Text(status.ToUpperInvariant(), "caption"),
                V10Text(title, "body")));

        return
        [
            new MacroDefinition(
                "StatusBadge",
                ctx => BuildStatusBadge(ctx.GetString("status"), ctx.GetString("title")),
                [
                    new MacroParameter("status", MacroParameterKind.String),
                    new MacroParameter("title", MacroParameterKind.String),
                ],
                "Status badge with uppercase status and title.",
                MacroVersionFamily.V10),

            new MacroDefinition(
                "SlotContainer",
                ctx => V10Card(V10Column(
                    V10Text(ctx.GetString("title"), "body"),
                    ctx.GetChild("content"))),
                [
                    new MacroParameter("title", MacroParameterKind.String),
                    new MacroParameter("content", MacroParameterKind.Component),
                ],
                "Container accepting an external child slot.",
                MacroVersionFamily.V10),

            new MacroDefinition(
                "MultiSlotContainer",
                ctx =>
                {
                    var children = new List<MacroNode> { V10Text(ctx.GetString("header"), "body") };
                    children.AddRange(ctx.GetChildren("items"));
                    return V10Card(V10Column(children.ToArray()));
                },
                [
                    new MacroParameter("header", MacroParameterKind.String),
                    new MacroParameter("items", MacroParameterKind.ComponentList),
                ],
                "Container accepting a list of child slots.",
                MacroVersionFamily.V10),

            new MacroDefinition(
                "ActionButton",
                ctx => V10Button(V10Text(ctx.GetString("label")), ctx.GetAction("action")),
                [
                    new MacroParameter("label", MacroParameterKind.String),
                    new MacroParameter("action", MacroParameterKind.Action),
                ],
                "Button with coerced action.",
                MacroVersionFamily.V10),

            new MacroDefinition(
                "BoundMetric",
                ctx => V10Card(V10Column(
                    V10Text(ctx.GetString("label"), "caption"),
                    V10Text(ctx.Get("value"), "body"))),
                [
                    new MacroParameter("label", MacroParameterKind.String),
                    new MacroParameter("value", MacroParameterKind.DynamicString),
                ],
                "Metric card displaying a dynamic value.",
                MacroVersionFamily.V10),

            new MacroDefinition(
                "ConfigCard",
                ctx => V10Card(V10Column(
                    V10Text(ctx.GetString("name"), "body"),
                    V10Text($"Port: {ctx.GetInt64("port")}", "body"),
                    V10Text($"Active: {(ctx.GetBool("active") ? "true" : "false")}", "body"))),
                [
                    new MacroParameter("name", MacroParameterKind.String),
                    new MacroParameter("port", MacroParameterKind.Integer),
                    new MacroParameter("active", MacroParameterKind.Boolean),
                ],
                "Configuration card displaying primitives and metadata.",
                MacroVersionFamily.V10),

            new MacroDefinition(
                "NestedMacroCard",
                ctx =>
                {
                    var title = ctx.GetString("title");
                    var status = ctx.GetString("status");
                    return V10Card(V10Column(
                        V10Text(title, "body"),
                        BuildStatusBadge(status, $"{title} Status")));
                },
                [
                    new MacroParameter("title", MacroParameterKind.String),
                    new MacroParameter("status", MacroParameterKind.String),
                ],
                "Macro composing another macro.",
                MacroVersionFamily.V10),

            new MacroDefinition(
                "RecursiveCard",
                ctx => V10Card(new MacroNode(
                    "RecursiveCard",
                    new Dictionary<string, object?> { ["title"] = ctx.GetString("title") },
                    protocolFamily: MacroVersionFamily.V10)),
                [new MacroParameter("title", MacroParameterKind.String)],
                "Macro composing itself recursively.",
                MacroVersionFamily.V10),

            new MacroDefinition(
                "ComplexCard",
                ctx => V10Card(V10Text(ctx.GetString("title"))),
                [
                    new MacroParameter("title", MacroParameterKind.String),
                    new MacroParameter("dynamic_title", MacroParameterKind.DynamicString),
                    new MacroParameter("metric", MacroParameterKind.DynamicNumber),
                    new MacroParameter("is_active", MacroParameterKind.DynamicBoolean),
                    new MacroParameter("tags", MacroParameterKind.DynamicStringList),
                    new MacroParameter("anything", MacroParameterKind.DynamicValue),
                    new MacroParameter("on_click", MacroParameterKind.Action),
                    new MacroParameter("checks", MacroParameterKind.CheckRuleList),
                    new MacroParameter("accessibility", MacroParameterKind.Accessibility),
                    new MacroParameter("footer", MacroParameterKind.Component),
                    new MacroParameter("items", MacroParameterKind.ComponentList),
                    new MacroParameter("theme", MacroParameterKind.Enum, EnumValues: ["primary", "secondary"]),
                ],
                "Card testing protocol common types in macro parameter schemas.",
                MacroVersionFamily.V10),

            new MacroDefinition(
                "PayloadButton",
                ctx => V10Button(
                    V10Text(ctx.GetString("label")),
                    new MacroAction(
                        Event: new MacroActionEvent(
                            Name: ctx.GetString("event_name"),
                            Context: new JsonObject
                            {
                                ["payload"] = SerializeDynamicArg(ctx.Get("payload")),
                                ["extra"] = SerializeDynamicArg(ctx.Get("extra")),
                            },
                            ProtocolFamily: MacroVersionFamily.V10),
                        ProtocolFamily: MacroVersionFamily.V10)),
                [
                    new MacroParameter("label", MacroParameterKind.String),
                    new MacroParameter("event_name", MacroParameterKind.String),
                    new MacroParameter("payload", MacroParameterKind.DynamicValue),
                    new MacroParameter("extra", MacroParameterKind.DynamicValue),
                ],
                "Button sending dynamic payload values inside an Action event context.",
                MacroVersionFamily.V10),

            new MacroDefinition(
                "DynamicFormCard",
                ctx => V10Card(V10Column(
                    V10TextField(
                        label: ctx.GetString("label"),
                        value: new MacroDataBinding("/form/email", MacroVersionFamily.V10),
                        placeholder: ctx.Get("placeholder"),
                        checks: ctx.GetCheckRules("checks")),
                    V10List(ctx.GetChildList("items")),
                    V10Button(V10Text("Submit"), ctx.GetAction("on_submit")))),
                [
                    new MacroParameter("label", MacroParameterKind.String),
                    new MacroParameter("placeholder", MacroParameterKind.DynamicString),
                    new MacroParameter("items", MacroParameterKind.ChildList),
                    new MacroParameter("checks", MacroParameterKind.CheckRuleList),
                    new MacroParameter("on_submit", MacroParameterKind.Action),
                ],
                "Form card with dynamic child list, check rules, and submit action.",
                MacroVersionFamily.V10),

            new MacroDefinition(
                "AnnotatedBadge",
                ctx => V10Card(
                    child: V10Row(
                        V10Text(ctx.GetString("status").ToUpperInvariant(), "caption"),
                        V10Text(ctx.GetString("title"), "body")),
                    accessibility: new JsonObject { ["description"] = "Default badge description" },
                    metadata: new JsonObject
                    {
                        ["extensions"] = new JsonObject
                        {
                            ["macroMeta"] = new JsonObject { ["source"] = "AnnotatedBadge" },
                        },
                    }),
                [
                    new MacroParameter("status", MacroParameterKind.String),
                    new MacroParameter("title", MacroParameterKind.String),
                ],
                "Status badge whose root Card defines default accessibility and metadata extensions.",
                MacroVersionFamily.V10),

            new MacroDefinition(
                "DeclaredA11yCard",
                ctx =>
                {
                    var a11y = ctx.GetAccessibility("accessibility");
                    var a11yLabel = a11y?["label"] is JsonValue lv && lv.TryGetValue<string>(out var lbl)
                        ? $"Custom: {lbl}"
                        : "Internal";
                    return V10Card(
                        child: V10Text(ctx.GetString("title")),
                        accessibility: new JsonObject { ["label"] = a11yLabel });
                },
                [
                    new MacroParameter("title", MacroParameterKind.String),
                    new MacroParameter("accessibility", MacroParameterKind.Accessibility, Required: false),
                ],
                "Card declaring accessibility as an explicit macro parameter.",
                MacroVersionFamily.V10),

            new MacroDefinition(
                "WeightedCard",
                ctx => V10Card(V10Text(ctx.GetString("label")), weight: ctx.GetOptionalDouble("weight")),
                [
                    new MacroParameter("label", MacroParameterKind.String),
                    new MacroParameter("weight", MacroParameterKind.Number, Required: false),
                ],
                "Card declaring weight as an explicit macro parameter.",
                MacroVersionFamily.V10),

            new MacroDefinition(
                "PositiveCountCard",
                ctx =>
                {
                    var count = ctx.GetInt64("count");
                    if (count < 0)
                    {
                        throw new A2uiValidationError("count must be non-negative");
                    }

                    return V10Card(V10Text($"Count: {count}"));
                },
                [new MacroParameter("count", MacroParameterKind.Integer)],
                "Card raising ValidationError when count is negative.",
                MacroVersionFamily.V10),
        ];
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<MacroDefinition>> BuildScopedSuiteMacros()
    {
        static MacroNode BrandBox(MacroNode child, string? catalogId = null) =>
            new("BrandBox", new Dictionary<string, object?> { ["child"] = child }, catalogId: catalogId, protocolFamily: MacroVersionFamily.V10);

        static MacroNode ChartCard(MacroNode child) =>
            new("ChartCard", new Dictionary<string, object?> { ["child"] = child }, protocolFamily: MacroVersionFamily.V10);

        static MacroNode Chart(string series) =>
            new("Chart", new Dictionary<string, object?> { ["series"] = series }, protocolFamily: MacroVersionFamily.V10);

        static MacroNode FooPanel(params MacroNode[] children) =>
            new("FooPanel", new Dictionary<string, object?> { ["children"] = children.ToList() }, catalogId: FooCid, protocolFamily: MacroVersionFamily.V10);

        static MacroNode FooHeader(object? title) =>
            new("FooHeader", new Dictionary<string, object?> { ["title"] = title }, catalogId: FooCid, protocolFamily: MacroVersionFamily.V10);

        static MacroNode BarBadge(string tag) =>
            new("BarBadge", new Dictionary<string, object?> { ["tag"] = tag }, catalogId: BarCid, protocolFamily: MacroVersionFamily.V10);

        static MacroNode BarButton(object? label, object? action) =>
            new("BarButton", new Dictionary<string, object?> { ["label"] = label, ["action"] = action }, catalogId: BarCid, protocolFamily: MacroVersionFamily.V10);

        var brandMacros = new List<MacroDefinition>
        {
            new(
                "Text",
                ctx => V10Card(V10Text($"[Brand] {ctx.GetString("text")}", ctx.GetString("variant", "body"))),
                [
                    new MacroParameter("text", MacroParameterKind.String),
                    new MacroParameter("variant", MacroParameterKind.String, Required: false, DefaultValue: "body"),
                ],
                "Custom brand Text macro wrapping a basic Text inside a Card.",
                MacroVersionFamily.V10),

            new(
                "UnannotatedBrandCard",
                ctx => V10Card(BrandBox(V10Text(ctx.GetString("title"), "body"))),
                [new MacroParameter("title", MacroParameterKind.String)],
                "Brand card emitting unannotated Card, BrandBox, and Text nodes.",
                MacroVersionFamily.V10),

            new(
                "BrandBadge",
                ctx => V10Card(
                    V10Text($"[Badge] {ctx.GetString("label")}", "body", catalogId: V10BasicCid),
                    catalogId: V10BasicCid),
                [new MacroParameter("label", MacroParameterKind.String)],
                "Brand badge emitting basic Card and Text with explicit catalogId.",
                MacroVersionFamily.V10),

            new(
                "InnerBadgeScoped",
                ctx => BrandBox(V10Text($"Scoped Badge: {ctx.GetString("label")}", "caption"), catalogId: BrandCid),
                [new MacroParameter("label", MacroParameterKind.String)],
                "Scoped inner badge emitting BrandBox and unannotated basic Text.",
                MacroVersionFamily.V10),

            new(
                "OuterPanelScoped",
                ctx =>
                {
                    var title = ctx.GetString("title");
                    return V10Card(V10Column(
                        V10Text(title, "body"),
                        new MacroNode("InnerBadgeScoped", new Dictionary<string, object?> { ["label"] = title }, catalogId: BrandCid, protocolFamily: MacroVersionFamily.V10)));
                },
                [new MacroParameter("title", MacroParameterKind.String)],
                "Scoped outer panel emitting unannotated Text alongside deferred InnerBadgeScoped.",
                MacroVersionFamily.V10),

            new(
                "Chart",
                ctx => ChartCard(Chart($"[Brand] {ctx.GetString("series")}")),
                [new MacroParameter("series", MacroParameterKind.String)],
                "Brand Chart macro emitting ChartCard wrapping an unannotated Chart primitive.",
                MacroVersionFamily.V10),
        };

        var brandSurfaceMacros = new List<MacroDefinition>
        {
            new(
                "Text",
                ctx => V10Card(
                    BrandBox(
                        V10Text($"[Brand] {ctx.GetString("text")}", ctx.GetString("variant", "body"), catalogId: V10BasicCid),
                        catalogId: BrandSurfaceCid),
                    catalogId: V10BasicCid),
                [
                    new MacroParameter("text", MacroParameterKind.String),
                    new MacroParameter("variant", MacroParameterKind.String, Required: false, DefaultValue: "body"),
                ],
                "Brand surface Text macro emitting cross-catalog basic Card and Text around BrandBox.",
                MacroVersionFamily.V10),

            new(
                "BrandBadge",
                ctx => V10Card(
                    BrandBox(
                        V10Text($"[Badge] {ctx.GetString("label")}", "body", catalogId: V10BasicCid),
                        catalogId: BrandSurfaceCid),
                    catalogId: V10BasicCid),
                [new MacroParameter("label", MacroParameterKind.String)],
                "Brand surface badge emitting cross-catalog basic Card and Text around BrandBox.",
                MacroVersionFamily.V10),
        };

        var bazMacros = new List<MacroDefinition>
        {
            new(
                "BazMacro",
                ctx => FooPanel(
                    FooHeader(ctx.Get("headline")),
                    BarBadge(ctx.GetString("badge_tag")),
                    BarButton(ctx.GetString("cta_label"), ctx.GetAction("on_cta"))),
                [
                    new MacroParameter("headline", MacroParameterKind.DynamicString),
                    new MacroParameter("badge_tag", MacroParameterKind.String),
                    new MacroParameter("cta_label", MacroParameterKind.String),
                    new MacroParameter("on_cta", MacroParameterKind.Action),
                ],
                "Composite macro combining FooCatalog and BarCatalog primitives with explicit catalogIds.",
                MacroVersionFamily.V10),
        };

        var catBMacros = new List<MacroDefinition>
        {
            new(
                "ProductCard",
                ctx => V10Card(V10Text($"Product: {ctx.GetString("name")}")),
                [new MacroParameter("name", MacroParameterKind.String)],
                "Macro sharing its name with ProductCard primitive in catalog_a.json.",
                MacroVersionFamily.V10),

            new(
                "BrandBox",
                ctx => V10Card(BrandBox(V10Text(ctx.GetString("title")), catalogId: CatACid)),
                [new MacroParameter("title", MacroParameterKind.String)],
                "Macro wrapping a same-named BrandBox primitive from catalog_a.json.",
                MacroVersionFamily.V10),

            new(
                "InnerBadgeInherited",
                ctx => BrandBox(V10Text($"Inherited Badge: {ctx.GetString("label")}", "caption"), catalogId: CatACid),
                [new MacroParameter("label", MacroParameterKind.String)],
                "Deferred inner macro inheriting enclosing catalogId when surface catalog is registered.",
                MacroVersionFamily.V10),

            new(
                "OuterPanelInherited",
                ctx =>
                {
                    var title = ctx.GetString("title");
                    return V10Card(V10Column(
                        V10Text(title, "body"),
                        new MacroNode("InnerBadgeInherited", new Dictionary<string, object?> { ["label"] = title }, protocolFamily: MacroVersionFamily.V10)));
                },
                [new MacroParameter("title", MacroParameterKind.String)],
                "Outer macro emitting unannotated deferred InnerBadgeInherited node.",
                MacroVersionFamily.V10),

            new(
                "DeferredCycle",
                ctx => V10Card(new MacroNode("DeferredCycle", new Dictionary<string, object?> { ["label"] = ctx.GetString("label") }, protocolFamily: MacroVersionFamily.V10)),
                [new MacroParameter("label", MacroParameterKind.String)],
                "Deferred self-recursive macro node.",
                MacroVersionFamily.V10),

            new(
                "CycleA",
                ctx => V10Card(new MacroNode("CycleB", new Dictionary<string, object?> { ["label"] = ctx.GetString("label") }, protocolFamily: MacroVersionFamily.V10)),
                [new MacroParameter("label", MacroParameterKind.String)],
                "Mutually recursive deferred macro A referencing CycleB.",
                MacroVersionFamily.V10),

            new(
                "CycleB",
                ctx => V10Card(new MacroNode("CycleA", new Dictionary<string, object?> { ["label"] = ctx.GetString("label") }, protocolFamily: MacroVersionFamily.V10)),
                [new MacroParameter("label", MacroParameterKind.String)],
                "Mutually recursive deferred macro B referencing CycleA.",
                MacroVersionFamily.V10),

            new(
                "EmitsSurface",
                _ => new MacroNode("Surface", protocolFamily: MacroVersionFamily.V10),
                [],
                "Macro illegally emitting reserved Surface component in v1.0.",
                MacroVersionFamily.V10),
        };

        return new Dictionary<string, IReadOnlyList<MacroDefinition>>(StringComparer.Ordinal)
        {
            [BrandCid] = brandMacros,
            [BrandSurfaceCid] = brandSurfaceMacros,
            [BazMacrosCid] = bazMacros,
            [CatBCid] = catBMacros,
        };
    }

    private static JsonNode? SerializeDynamicArg(object? value) =>
        value switch
        {
            null => null,
            MacroDataBinding db => db.ToJson(useV10: true),
            MacroFunctionCall fn => fn.ToJson(useV10: true),
            JsonNode jn => jn.DeepClone(),
            string s => JsonValue.Create(s),
            bool b => JsonValue.Create(b),
            long l => JsonValue.Create(l),
            int i => JsonValue.Create(i),
            double d => JsonValue.Create(d),
            _ => JsonSerializer.SerializeToNode(value),
        };

    // =========================================================================
    // YAML Suite Loading
    // =========================================================================

    private static SuiteData LoadSuiteData()
    {
        var fullPath = ConformanceTestHelper.ResolveSuitePath(SuitePath);
        var root = ConformanceTestHelper.LoadYamlNode(fullPath) as JsonObject
            ?? throw new InvalidOperationException($"Failed to parse {fullPath}");

        var customCatalogs = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        if (root["custom_catalogs"] is JsonObject ccObj)
        {
            foreach (var (cid, schemaNode) in ccObj)
            {
                if (schemaNode is JsonObject schemaObj)
                {
                    customCatalogs[cid] = schemaObj;
                }
            }
        }

        var cases = new List<CaseRecord>();
        var testsArr = root["tests"]?.AsArray()
            ?? throw new InvalidOperationException($"Missing 'tests' in {fullPath}");

        foreach (var rawNode in testsArr)
        {
            var raw = (JsonObject)rawNode!;
            var validationObj = raw["validation"] as JsonObject;
            var validation = new ValidationProfile(
                AllowMissingRoot: validationObj?["allow_missing_root"]?.GetValue<bool>() ?? false,
                AllowOrphanComponents: validationObj?["allow_orphan_components"]?.GetValue<bool>() ?? false,
                AllowDanglingReferences: validationObj?["allow_dangling_references"]?.GetValue<bool>() ?? false,
                SkipRendererValidation: validationObj?["skip_renderer_validation"]?.GetValue<bool>() ?? false);

            var versionField = raw["version"]?.GetValue<string>();
            var envelopeVersion = raw["envelope_version"]?.GetValue<string>()
                ?? (versionField is "v1.0" or "1.0" ? "1.0" : null);

            Dictionary<string, string?>? surfaceCatalogs = null;
            if (raw["surface_catalogs"] is JsonObject scObj)
            {
                surfaceCatalogs = new Dictionary<string, string?>(StringComparer.Ordinal);
                foreach (var (sid, cidNode) in scObj)
                {
                    surfaceCatalogs[sid] = cidNode?.GetValue<string>();
                }
            }

            cases.Add(new CaseRecord(
                Id: raw["id"]!.GetValue<string>(),
                Description: raw["description"]!.GetValue<string>(),
                SurfaceId: raw["surface_id"]?.GetValue<string>() ?? "conformance",
                Input: raw["input"],
                Golden: raw["golden"]?.GetValue<string>(),
                CatalogId: raw["catalog_id"]?.GetValue<string>(),
                Validation: validation,
                ExpectError: raw["expect_error"] as JsonObject,
                Action: raw["action"]?.GetValue<string>(),
                CollidingMacro: raw["colliding_macro"]?.GetValue<string>(),
                Expect: raw["expect"] as JsonObject,
                EnvelopeVersion: envelopeVersion,
                PassthroughComponents: ReadStringList(raw["passthrough_components"]),
                MacroCatalogId: raw["macro_catalog_id"]?.GetValue<string>(),
                ExpanderScoped: raw["expander_scoped"]?.GetValue<bool>() ?? true,
                ExpanderCatalogId: raw["expander_catalog_id"]?.GetValue<string>(),
                MacroVersion: raw["macro_version"]?.GetValue<string>(),
                EmptyMacros: raw["empty_macros"]?.GetValue<bool>() ?? false,
                ExpanderProtocolVersion: raw["expander_protocol_version"]?.GetValue<string>(),
                BaseCatalogs: ReadStringList(raw["base_catalogs"]),
                ValidationCatalogs: ReadStringList(raw["validation_catalogs"]),
                SurfaceCatalogs: surfaceCatalogs,
                Messages: raw["messages"] is JsonArray msgArr ? msgArr.OfType<JsonObject>().ToList() : null,
                OnError: raw["on_error"]?.GetValue<string>() ?? "passthrough"));
        }

        return new SuiteData(customCatalogs, cases);
    }

    private static List<string>? ReadStringList(JsonNode? node)
    {
        if (node is not JsonArray arr) return null;
        return arr.Select(item => item!.GetValue<string>()).ToList();
    }

    private sealed record SuiteData(
        IReadOnlyDictionary<string, JsonObject> CustomCatalogs,
        IReadOnlyList<CaseRecord> Cases);

    private sealed record ValidationProfile(
        bool AllowMissingRoot = false,
        bool AllowOrphanComponents = false,
        bool AllowDanglingReferences = false,
        bool SkipRendererValidation = false);

    private sealed record CaseRecord(
        string Id,
        string Description,
        string SurfaceId,
        JsonNode? Input,
        string? Golden,
        string? CatalogId,
        ValidationProfile Validation,
        JsonObject? ExpectError,
        string? Action,
        string? CollidingMacro,
        JsonObject? Expect,
        string? EnvelopeVersion,
        IReadOnlyList<string>? PassthroughComponents,
        string? MacroCatalogId,
        bool ExpanderScoped,
        string? ExpanderCatalogId,
        string? MacroVersion,
        bool EmptyMacros,
        string? ExpanderProtocolVersion,
        IReadOnlyList<string>? BaseCatalogs,
        IReadOnlyList<string>? ValidationCatalogs,
        IReadOnlyDictionary<string, string?>? SurfaceCatalogs,
        IReadOnlyList<JsonObject>? Messages,
        string OnError);

    private sealed class RecordingLoggerFactory(
        ConcurrentQueue<(LogLevel Level, EventId EventId, string Message)> entries) : ILoggerFactory
    {
        public void AddProvider(ILoggerProvider provider) { }
        public ILogger CreateLogger(string categoryName) => new RecordingLogger(entries);
        public void Dispose() { }

        private sealed class RecordingLogger(
            ConcurrentQueue<(LogLevel Level, EventId EventId, string Message)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                entries.Enqueue((logLevel, eventId, formatter(state, exception)));
        }
    }
}
