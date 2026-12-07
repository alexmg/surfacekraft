using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

/// <summary>
/// Conformance tests for core suites whose runtime scope is implemented by <c>Surfacekraft.A2ui.AgentSdk</c>:
/// <c>core/data_deletion.yaml</c>, <c>core/data_model_pointers.yaml</c>,
/// <c>core/composition_constraints.yaml</c>, <c>core/error_responses.yaml</c>,
/// and <c>core/reserved_keys.yaml</c>.
/// </summary>
public sealed class CoreAgentConformanceTests
{
    public static TheoryData<string, int, string> CoreCases
    {
        get
        {
            var suites = new[]
            {
                "core/data_deletion.yaml",
                "core/data_model_pointers.yaml",
                "core/composition_constraints.yaml",
                "core/error_responses.yaml",
                "core/reserved_keys.yaml",
            };

            var data = new TheoryData<string, int, string>();
            foreach (var suite in suites)
            {
                var cases = ConformanceTestHelper.LoadSuite(suite).OfType<JsonObject>().ToList();
                for (var i = 0; i < cases.Count; i++)
                {
                    var name = ConformanceTestHelper.AsString(cases[i]["name"]) ?? $"case_{i}";
                    data.Add(suite, i, name);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(CoreCases))]
    public void CoreAgentSuites_Conformance(string suitePath, int index, string caseName)
    {
        var cases = ConformanceTestHelper.LoadSuite(suitePath);
        var testCase = ConformanceTestHelper.AsObject(cases[index])!;
        var action = ConformanceTestHelper.AsString(testCase["action"]) ?? "validate";

        Assert.True(
            action is "validate" or "process_messages",
            $"{suitePath}::{caseName}: unexpected action '{action}'.");

        RunStatefulValidationCase(suitePath, testCase, caseName);

        if (suitePath == "core/data_model_pointers.yaml")
        {
            RunDirectDataModelPointerCheck(testCase);
        }
    }

    private static void RunStatefulValidationCase(string suitePath, JsonObject testCase, string caseName)
    {
        var versionStr = ResolveProtocolVersion(testCase);
        var version = ConformanceTestHelper.ParseVersion(versionStr);
        var config = ResolveValidationConfig(testCase);

        var caseExpectError = ConformanceTestHelper.GetProp(testCase, "expect_error");
        var isCatalogErrorCase = IsCatalogErrorExpected(caseExpectError) ||
            (testCase["steps"] is JsonArray stepArr &&
             stepArr.OfType<JsonObject>().Any(s => IsCatalogErrorExpected(ConformanceTestHelper.GetProp(s, "expect_error"))));

        var catalogs = BuildCatalogsForCase(testCase, version, caseName, isCatalogErrorCase);
        var state = new RendererState(catalogs);

        var steps = ConformanceTestHelper.AsArray(testCase["steps"]);
        if (steps is null)
        {
            steps = new JsonArray
            {
                new JsonObject
                {
                    ["messages"] = testCase["messages"]?.DeepClone() ?? testCase["payload"]?.DeepClone(),
                    ["expectError"] = caseExpectError?.DeepClone(),
                },
            };
        }

        for (var stepIndex = 0; stepIndex < steps.Count; stepIndex++)
        {
            var step = ConformanceTestHelper.AsObject(steps[stepIndex]) ?? new JsonObject();
            var messages = step["messages"] ?? step["payload"] ?? testCase["messages"] ?? testCase["payload"];
            if (messages is null)
            {
                throw new InvalidOperationException($"{suitePath}::{caseName} step {stepIndex} is missing 'messages'/'payload'.");
            }

            var expectError = ConformanceTestHelper.GetProp(step, "expect_error") ?? caseExpectError;
            if (ConformanceTestHelper.HasExpectError(expectError))
            {
                Exception? caught = null;
                try
                {
                    state.Apply(messages, config);
                }
                catch (Exception ex)
                {
                    caught = ex;
                }

                if (caught is null)
                {
                    throw new Xunit.Sdk.XunitException(
                        $"{suitePath}::{caseName} step {stepIndex}: expected error but validation succeeded.");
                }

                AssertExpectErrorMatches(expectError!, caught, stepIndex);
            }
            else
            {
                state.Apply(messages, config);
            }
        }

        if (testCase["expect"] is JsonObject expectObj &&
            expectObj["surfaces"] is JsonObject expSurfaces)
        {
            foreach (var kv in expSurfaces)
            {
                var surface = state.GetSurface(kv.Key);
                Assert.NotNull(surface);
                var expSurf = ConformanceTestHelper.AsObject(kv.Value)!;

                if (expSurf["dataModel"] is JsonNode expDataModel)
                {
                    Assert.True(
                        JsonNode.DeepEquals(expDataModel, surface!.DataModel.RawData),
                        $"{suitePath}::{caseName}: surface '{kv.Key}' dataModel mismatch.\nExpected: {expDataModel.ToJsonString()}\nActual: {surface.DataModel.RawData.ToJsonString()}");
                }

                if (ExpectedComponentsById(expSurf["components"]) is { } expComps)
                {
                    foreach (var compKv in expComps)
                    {
                        var actualComp = surface!.GetComponent(compKv.Key);
                        Assert.True(actualComp is not null, $"{suitePath}::{caseName}: missing expected component '{compKv.Key}'.");
                        var expComp = ConformanceTestHelper.AsObject(compKv.Value)!;
                        var actualTree = actualComp!.ComponentTree;
                        foreach (var propKv in expComp)
                        {
                            Assert.True(
                                actualTree.ContainsKey(propKv.Key),
                                $"{suitePath}::{caseName}: component '{compKv.Key}' missing property '{propKv.Key}'.");
                            Assert.True(
                                JsonNode.DeepEquals(propKv.Value, actualTree[propKv.Key]),
                                $"{suitePath}::{caseName}: component '{compKv.Key}.{propKv.Key}' mismatch. Expected {propKv.Value?.ToJsonString()}, got {actualTree[propKv.Key]?.ToJsonString()}");
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Reads the components of an expected surface: a map keyed by component id, or the
    /// list the messages hold, each component carrying its 'id'.
    /// </summary>
    private static JsonObject? ExpectedComponentsById(JsonNode? components)
    {
        switch (components)
        {
            case JsonObject byId:
                return byId;
            case JsonArray list:
                var map = new JsonObject();
                foreach (var item in list)
                {
                    if (item is JsonObject comp &&
                        ConformanceTestHelper.AsString(comp["id"]) is { Length: > 0 } id)
                    {
                        map[id] = comp.DeepClone();
                    }
                }

                return map;
            default:
                return null;
        }
    }

    private static void RunDirectDataModelPointerCheck(JsonObject testCase)
    {
        var steps = ConformanceTestHelper.AsArray(testCase["steps"])!;
        DataModel? model = null;

        for (var i = 0; i < steps.Count; i++)
        {
            var step = ConformanceTestHelper.AsObject(steps[i])!;
            var payload = ConformanceTestHelper.AsArray(step["payload"])!;
            var expectErr = ConformanceTestHelper.GetProp(step, "expect_error");

            void ExecutePayload()
            {
                foreach (var msg in payload.OfType<JsonObject>())
                {
                    if (msg["createSurface"] is JsonObject cs)
                    {
                        model = new DataModel(cs["dataModel"] as JsonObject);
                    }
                    else if (msg["updateDataModel"] is JsonObject udm)
                    {
                        Assert.NotNull(model);
                        var path = ConformanceTestHelper.AsString(udm["path"]) ?? "/";
                        model!.Set(path, udm["value"]);
                    }
                }
            }

            if (ConformanceTestHelper.HasExpectError(expectErr))
            {
                var ex = Assert.Throws<A2uiDataError>(ExecutePayload);
                var expectedMsg = ConformanceTestHelper.AsErrorMessage(expectErr);
                if (!string.IsNullOrEmpty(expectedMsg))
                {
                    Assert.Contains(expectedMsg, ex.Message, StringComparison.OrdinalIgnoreCase);
                }
            }
            else
            {
                ExecutePayload();
            }
        }

        var expectedDataModel = testCase["expect"]?["surfaces"]?["s1"]?["dataModel"];
        if (expectedDataModel is not null)
        {
            Assert.NotNull(model);
            Assert.True(
                JsonNode.DeepEquals(expectedDataModel, model!.RawData),
                $"Direct DataModel mismatch.\nExpected: {expectedDataModel.ToJsonString()}\nActual: {model.RawData.ToJsonString()}");
        }
    }

    private static string ResolveProtocolVersion(JsonObject testCase)
    {
        var top = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(testCase, "protocol_version"));
        if (!string.IsNullOrEmpty(top))
        {
            return top;
        }

        if (testCase["catalog"] is JsonObject cat &&
            ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(cat, "protocol_version")) is { Length: > 0 } catVer)
        {
            return catVer;
        }

        return "v0.9";
    }

    private static ValidationConfig ResolveValidationConfig(JsonObject testCase)
    {
        if (testCase["validationConfig"] is JsonObject vc)
        {
            return new ValidationConfig(
                rootId: ConformanceTestHelper.AsString(vc["rootId"]) ?? "root",
                allowOrphanComponents: vc["allowOrphanComponents"] is not null && ConformanceTestHelper.AsBool(vc["allowOrphanComponents"]),
                allowDanglingReferences: vc["allowDanglingReferences"] is not null && ConformanceTestHelper.AsBool(vc["allowDanglingReferences"]),
                allowMissingRoot: vc["allowMissingRoot"] is not null && ConformanceTestHelper.AsBool(vc["allowMissingRoot"]),
                allowUnknownElements: vc["allowUnknownElements"] is not null && ConformanceTestHelper.AsBool(vc["allowUnknownElements"]),
                validateTopology: vc["validateTopology"] is null || ConformanceTestHelper.AsBool(vc["validateTopology"]),
                validateRecursionAndPaths: vc["validateRecursionAndPaths"] is null || ConformanceTestHelper.AsBool(vc["validateRecursionAndPaths"]));
        }

        var strictModeNode = testCase["strictMode"];
        var strictMode = strictModeNode is null || ConformanceTestHelper.AsBool(strictModeNode);
        return strictMode ? ValidationConfig.Strict : ValidationConfig.Relaxed;
    }

    private static List<A2uiCatalog> BuildCatalogsForCase(
        JsonObject testCase,
        A2uiVersion version,
        string caseName,
        bool isCatalogErrorCase)
    {
        var catalogsById = new Dictionary<string, A2uiCatalog>(StringComparer.Ordinal);
        var specifiedCatalogs = new List<A2uiCatalog>();
        var basic = BasicCatalog.BasicCatalog.GetCatalog(version);
        var versionValue = version.CanonicalValue();

        void RegisterCatalog(A2uiCatalog cat, bool isSpecified)
        {
            if (!catalogsById.ContainsKey(cat.CatalogId))
            {
                catalogsById[cat.CatalogId] = cat;
            }

            if (isSpecified && !specifiedCatalogs.Contains(cat))
            {
                specifiedCatalogs.Add(cat);
            }
        }

        if (testCase["catalog"] is JsonObject catSpec)
        {
            if (catSpec["catalogSchema"] is JsonObject nestedSchema)
            {
                var cId = ConformanceTestHelper.AsString(catSpec["catalogId"])
                    ?? ConformanceTestHelper.AsString(nestedSchema["catalogId"])
                    ?? $"catalog-{caseName}";
                RegisterCatalog(A2uiCatalog.FromJson(nestedSchema, versionValue, cId), isSpecified: true);
            }
            else if (catSpec.ContainsKey("components") || catSpec.ContainsKey("catalogId"))
            {
                var cId = ConformanceTestHelper.AsString(catSpec["catalogId"])
                    ?? $"catalog-{caseName}";
                RegisterCatalog(BuildInlineCatalog(catSpec, cId, versionValue), isSpecified: true);
            }
        }

        if (testCase["catalogPaths"] is JsonArray catPaths)
        {
            foreach (var pNode in catPaths)
            {
                var relPath = ConformanceTestHelper.AsString(pNode);
                if (string.IsNullOrEmpty(relPath))
                {
                    continue;
                }

                var normPath = relPath.Replace('\\', '/');
                if (normPath.Contains("basic/catalog.json", StringComparison.Ordinal) ||
                    normPath.Contains("basic/v", StringComparison.Ordinal) ||
                    normPath.Contains("standard_catalog_definition.json", StringComparison.Ordinal))
                {
                    RegisterCatalog(basic, isSpecified: true);
                    continue;
                }

                var jsonDoc = ConformanceTestHelper.LoadJsonFile(relPath);
                var cId = ConformanceTestHelper.AsString(jsonDoc["catalogId"])
                    ?? ConformanceTestHelper.AsString(jsonDoc["id"])
                    ?? "test-catalog";
                RegisterCatalog(A2uiCatalog.FromJson(jsonDoc, versionValue, cId), isSpecified: true);
            }
        }

        if (!isCatalogErrorCase)
        {
            var aliasSource = specifiedCatalogs.FirstOrDefault() ?? basic;
            foreach (var aliasId in new[] { "standard", "basic", "test-catalog", "v0.8:basic", "v0.9:basic", "v1.0:basic" })
            {
                if (!catalogsById.ContainsKey(aliasId))
                {
                    catalogsById[aliasId] = CloneWithCatalogId(aliasSource, aliasId);
                }
            }
        }

        var result = new List<A2uiCatalog>();
        result.AddRange(specifiedCatalogs);
        if (specifiedCatalogs.Count == 0 && !result.Contains(basic))
        {
            result.Add(basic);
        }

        foreach (var cat in catalogsById.Values)
        {
            if (!result.Contains(cat))
            {
                result.Add(cat);
            }
        }

        return result;
    }

    private static A2uiCatalog BuildInlineCatalog(JsonObject spec, string catalogId, string protocolVersion)
    {
        var schema = new JsonObject
        {
            ["catalogId"] = catalogId,
            ["protocolVersion"] = protocolVersion,
        };

        if (spec["$schema"] is JsonNode sNode)
        {
            schema["$schema"] = sNode.DeepClone();
        }

        if (spec["components"] is JsonObject comps)
        {
            schema["components"] = comps.DeepClone();
        }

        if (spec["functions"] is JsonObject fns)
        {
            schema["functions"] = fns.DeepClone();
        }

        if (spec["$defs"] is JsonObject defs)
        {
            schema["$defs"] = defs.DeepClone();
        }

        return A2uiCatalog.FromJson(schema, protocolVersion, catalogId);
    }

    private static A2uiCatalog CloneWithCatalogId(A2uiCatalog source, string catalogId)
    {
        var doc = source.ToJson();
        doc["catalogId"] = catalogId;
        return A2uiCatalog.FromJson(doc, source.ProtocolVersion, catalogId);
    }

    private static bool IsCatalogErrorExpected(JsonNode? expectError) =>
        expectError is JsonObject obj &&
        ConformanceTestHelper.AsString(obj["category"]) is "CatalogError" or "A2uiCatalogError";

    private static void AssertExpectErrorMatches(JsonNode expectError, Exception caught, int stepIndex)
    {
        if (expectError is not JsonObject expObj)
        {
            return;
        }

        var category = ConformanceTestHelper.AsString(expObj["category"]);
        if (!string.IsNullOrEmpty(category))
        {
            AssertCategoryMatches(category, caught, stepIndex);
        }

        if (expObj["message"] is JsonValue mv && mv.TryGetValue<string>(out var expMsg) && !string.IsNullOrEmpty(expMsg))
        {
            Assert.True(
                caught.Message.Contains(expMsg, StringComparison.OrdinalIgnoreCase) ||
                Regex.IsMatch(caught.Message, expMsg, RegexOptions.IgnoreCase | RegexOptions.Singleline),
                $"Step {stepIndex}: expected message '{expMsg}', got '{caught.Message}'.");
        }

        var rendererErr = expObj["rendererError"]?["error"] as JsonObject;
        var rendererErrMsg = ConformanceTestHelper.AsString(rendererErr?["message"]);
        if (!string.IsNullOrEmpty(rendererErrMsg))
        {
            Assert.Contains(rendererErrMsg, caught.Message, StringComparison.OrdinalIgnoreCase);
        }

        if (caught is A2uiError a2uiErr)
        {
            var expCode = ConformanceTestHelper.AsString(expObj["code"]) ?? ConformanceTestHelper.AsString(rendererErr?["code"]);
            if (!string.IsNullOrEmpty(expCode))
            {
                Assert.True(
                    string.Equals(expCode, a2uiErr.Code, StringComparison.OrdinalIgnoreCase),
                    $"Step {stepIndex}: expected code '{expCode}', got '{a2uiErr.Code}' ({caught.Message})");
            }

            var expSurfaceId = ConformanceTestHelper.AsString(expObj["surfaceId"]) ?? ConformanceTestHelper.AsString(rendererErr?["surfaceId"]);
            if (expSurfaceId is not null)
            {
                Assert.True(
                    string.Equals(expSurfaceId, a2uiErr.SurfaceId ?? string.Empty, StringComparison.Ordinal) ||
                    (expSurfaceId == "" && string.IsNullOrEmpty(a2uiErr.SurfaceId)),
                    $"Step {stepIndex}: expected surfaceId '{expSurfaceId}', got '{a2uiErr.SurfaceId}'");
            }

            var expPath = ConformanceTestHelper.AsString(expObj["path"]) ?? ConformanceTestHelper.AsString(rendererErr?["path"]);
            if (!string.IsNullOrEmpty(expPath))
            {
                Assert.True(
                    string.Equals(expPath, a2uiErr.Path, StringComparison.Ordinal),
                    $"Step {stepIndex}: expected path '{expPath}', got '{a2uiErr.Path}'");
            }

            var expFnCallId = ConformanceTestHelper.AsString(expObj["functionCallId"]) ?? ConformanceTestHelper.AsString(rendererErr?["functionCallId"]);
            if (!string.IsNullOrEmpty(expFnCallId))
            {
                Assert.True(
                    string.Equals(expFnCallId, a2uiErr.FunctionCallId, StringComparison.Ordinal),
                    $"Step {stepIndex}: expected functionCallId '{expFnCallId}', got '{a2uiErr.FunctionCallId}'");
            }

            if (expObj["details"] is JsonArray expDetails && expDetails.Count > 0)
            {
                Assert.NotEmpty(a2uiErr.Details);
                foreach (var expDetail in expDetails.OfType<JsonObject>())
                {
                    var dCode = ConformanceTestHelper.AsString(expDetail["code"]);
                    var dPath = ConformanceTestHelper.AsString(expDetail["path"]);
                    var matched = a2uiErr.Details.Any(d =>
                        (string.IsNullOrEmpty(dCode) || string.Equals(dCode, d.Code, StringComparison.OrdinalIgnoreCase)) &&
                        (string.IsNullOrEmpty(dPath) || string.Equals(dPath, d.Path, StringComparison.Ordinal)));
                    Assert.True(
                        matched,
                        $"Step {stepIndex}: expected detail ({dPath}:{dCode}) not found in [{string.Join(", ", a2uiErr.Details.Select(d => $"{d.Path}:{d.Code}"))}]");
                }
            }
        }
    }

    private static void AssertCategoryMatches(string category, Exception caught, int stepIndex)
    {
        var matches = category switch
        {
            "ValidationError" or "A2uiValidationError" => caught is A2uiValidationError,
            "IntegrityError" or "A2uiIntegrityError" => caught is A2uiIntegrityError,
            "RecursionError" or "A2uiRecursionError" => caught is A2uiRecursionError,
            "CatalogError" or "A2uiCatalogError" => caught is A2uiCatalogError ||
                (caught is A2uiValidationError ve && ve.Code == "CATALOG_NOT_FOUND"),
            "DataError" or "A2uiDataError" => caught is A2uiDataError or A2uiValidationError,
            "ExpressionError" or "A2uiExpressionError" => caught is A2uiExpressionError or A2uiValidationError,
            _ => true,
        };

        Assert.True(matches, $"Step {stepIndex}: expected category '{category}', got {caught.GetType().Name}: {caught.Message}");
    }
}
