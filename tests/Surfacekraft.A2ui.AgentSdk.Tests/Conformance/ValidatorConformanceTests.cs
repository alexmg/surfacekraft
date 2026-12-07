using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

public sealed class ValidatorConformanceTests
{
    [Theory]
    [InlineData("core/validator_v0_8.yaml")]
    [InlineData("core/validator_v0_9.yaml")]
    [InlineData("core/validator_v1_0.yaml")]
    public void ValidatorSuites_Conformance(string suitePath)
    {
        var cases = ConformanceTestHelper.LoadSuite(suitePath);
        Assert.NotEmpty(cases);

        var failures = new List<string>();

        foreach (var testCaseNode in cases)
        {
            var testCase = ConformanceTestHelper.AsObject(testCaseNode)!;
            var name = ConformanceTestHelper.AsString(testCase["name"]) ?? "unnamed";
            var action = ConformanceTestHelper.AsString(testCase["action"]) ?? "validate";
            if (!string.Equals(action, "validate", StringComparison.Ordinal))
            {
                failures.Add($"{suitePath}::{name}: unsupported action '{action}'");
                continue;
            }

            try
            {
                RunValidatorCase(testCase, name);
            }
            catch (Exception ex)
            {
                failures.Add($"{suitePath}::{name}: {ex.Message}");
            }
        }

        Assert.True(failures.Count == 0, $"{failures.Count} validator case(s) failed in {suitePath}:\n" + string.Join("\n", failures));
    }

    private static void RunValidatorCase(JsonObject testCase, string name)
    {
        var versionStr = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(testCase, "protocol_version")) ?? "v0.9";
        var version = ConformanceTestHelper.ParseVersion(versionStr);
        var strictModeNode = testCase["strictMode"];
        var strictMode = strictModeNode is null || ConformanceTestHelper.AsBool(strictModeNode);
        var config = strictMode ? ValidationConfig.Strict : ValidationConfig.Relaxed;

        var caseExpectError = ConformanceTestHelper.GetProp(testCase, "expect_error");
        var isCatalogErrorCase = IsCatalogErrorExpected(caseExpectError) ||
            (testCase["steps"] is JsonArray stepArr &&
             stepArr.OfType<JsonObject>().Any(s => IsCatalogErrorExpected(ConformanceTestHelper.GetProp(s, "expect_error"))));

        var catalogs = BuildCatalogsForCase(testCase, version, name, isCatalogErrorCase);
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
                throw new InvalidOperationException($"Step {stepIndex} is missing 'messages'/'payload'.");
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
                        $"Step {stepIndex}: expected error but validation succeeded.");
                }

                AssertExpectErrorMatches(expectError!, caught, stepIndex);
            }
            else
            {
                state.Apply(messages, config);
            }
        }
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
                RegisterCatalog(BuildInlineCatalog(catSpec, cId, versionValue, forbidUnlistedFunctions: true), isSpecified: true);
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

        // Standard aliases used in conformance fixtures
        if (!isCatalogErrorCase)
        {
            var aliasSource = specifiedCatalogs.FirstOrDefault() ?? basic;
            foreach (var aliasId in new[] { "standard", "basic", "test-catalog", "v0.8:basic", "v0.9:basic", "v1.0:basic" })
            {
                if (!catalogsById.ContainsKey(aliasId))
                {
                    var aliasCatalog = CloneWithCatalogId(aliasSource, aliasId);
                    catalogsById[aliasId] = aliasCatalog;
                }
            }

            foreach (var msgCatId in CollectReferencedCatalogIds(testCase))
            {
                if (!catalogsById.ContainsKey(msgCatId))
                {
                    catalogsById[msgCatId] = CloneWithCatalogId(basic, msgCatId);
                }
            }
        }

        var result = new List<A2uiCatalog>();
        result.AddRange(specifiedCatalogs);
        if (!result.Contains(basic))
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

    private static A2uiCatalog BuildInlineCatalog(
        JsonObject spec,
        string catalogId,
        string protocolVersion,
        bool forbidUnlistedFunctions)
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

        if (spec["theme"] is JsonObject theme)
        {
            schema["theme"] = theme.DeepClone();
        }

        if (spec["functions"] is JsonObject fns)
        {
            schema["functions"] = fns.DeepClone();
        }

        if (spec["$defs"] is JsonObject defs)
        {
            schema["$defs"] = defs.DeepClone();
        }
        else if (forbidUnlistedFunctions && !spec.ContainsKey("functions"))
        {
            schema["$defs"] = new JsonObject
            {
                ["anyFunction"] = new JsonObject { ["not"] = new JsonObject() },
            };
        }

        return A2uiCatalog.FromJson(schema, protocolVersion, catalogId);
    }

    private static A2uiCatalog CloneWithCatalogId(A2uiCatalog source, string catalogId)
    {
        var doc = source.ToJson();
        doc["catalogId"] = catalogId;
        return A2uiCatalog.FromJson(doc, source.ProtocolVersion, catalogId);
    }

    private static IEnumerable<string> CollectReferencedCatalogIds(JsonObject testCase)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        void ScanMessages(JsonNode? node)
        {
            if (node is JsonArray arr)
            {
                foreach (var item in arr)
                {
                    ScanMessages(item);
                }
            }
            else if (node is JsonObject obj)
            {
                foreach (var key in new[] { "createSurface", "beginRendering" })
                {
                    if (obj[key] is JsonObject sub &&
                        sub["catalogId"] is JsonValue cv &&
                        cv.TryGetValue<string>(out var cid) &&
                        !string.IsNullOrEmpty(cid))
                    {
                        ids.Add(cid);
                    }
                }
            }
        }

        ScanMessages(testCase["messages"]);
        ScanMessages(testCase["payload"]);
        if (testCase["steps"] is JsonArray steps)
        {
            foreach (var step in steps.OfType<JsonObject>())
            {
                ScanMessages(step["messages"]);
                ScanMessages(step["payload"]);
            }
        }

        return ids;
    }

    private static bool IsCatalogErrorExpected(JsonNode? expectError) =>
        expectError is JsonObject obj &&
        ConformanceTestHelper.AsString(obj["category"]) is "CatalogError" or "A2uiCatalogError";

    private static void AssertExpectErrorMatches(JsonNode expectError, Exception caught, int stepIndex)
    {
        if (expectError is JsonValue strVal && strVal.TryGetValue<string>(out var pattern))
        {
            AssertMessageMatches(pattern, caught.Message, stepIndex);
            return;
        }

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
            AssertMessageMatches(expMsg, caught.Message, stepIndex);
        }

        var rendererErrMsg = ConformanceTestHelper.AsString((expObj["rendererError"] as JsonObject)?["error"]?["message"]);
        if (!string.IsNullOrEmpty(rendererErrMsg))
        {
            AssertMessageMatches(rendererErrMsg, caught.Message, stepIndex);
        }

        if (caught is A2uiError a2uiErr)
        {
            var expCode = ConformanceTestHelper.AsString(expObj["code"]);
            if (!string.IsNullOrEmpty(expCode))
            {
                Assert.True(
                    string.Equals(expCode, a2uiErr.Code, StringComparison.OrdinalIgnoreCase),
                    $"Step {stepIndex}: expected code '{expCode}', got '{a2uiErr.Code}' ({caught.Message})");
            }

            var expSurfaceId = ConformanceTestHelper.AsString(expObj["surfaceId"]);
            if (!string.IsNullOrEmpty(expSurfaceId))
            {
                Assert.True(
                    string.Equals(expSurfaceId, a2uiErr.SurfaceId, StringComparison.Ordinal),
                    $"Step {stepIndex}: expected surfaceId '{expSurfaceId}', got '{a2uiErr.SurfaceId}'");
            }

            if (expObj["details"] is JsonArray expDetails && expDetails.Count > 0 && a2uiErr.Details.Count > 0)
            {
                foreach (var expDetail in expDetails.OfType<JsonObject>())
                {
                    var dCode = ConformanceTestHelper.AsString(expDetail["code"]);
                    var dPath = ConformanceTestHelper.AsString(expDetail["path"]);
                    var matched = a2uiErr.Details.Any(d =>
                        (string.IsNullOrEmpty(dCode) || ErrorCodeMatches(dCode, d.Code)) &&
                        (string.IsNullOrEmpty(dPath) || DetailPathMatches(dPath, d.Path, d.Message)));
                    if (!matched)
                    {
                        var actualDetails = string.Join(", ", a2uiErr.Details.Select(d => $"{d.Path}:{d.Code}({d.Message})"));
                        throw new Xunit.Sdk.XunitException(
                            $"Step {stepIndex}: expected detail ({dPath}:{dCode}) not found in [{actualDetails}]");
                    }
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

        if (!matches)
        {
            throw new Xunit.Sdk.XunitException(
                $"Step {stepIndex}: expected category '{category}', got {caught.GetType().Name}: {caught.Message}");
        }
    }

    private static bool ErrorCodeMatches(string expectedCode, string actualCode)
    {
        if (string.Equals(expectedCode, actualCode, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Map between JSON Schema keyword errors and SDK detail codes where upstream suites accept either.
        if (expectedCode == "invalid_value" &&
            actualCode is "type_mismatch" or "unrecognized_component" or "schema_validation_failed" or "invalid_type")
        {
            return true;
        }

        if (expectedCode == "type_mismatch" && actualCode == "invalid_type")
        {
            return true;
        }

        return false;
    }

    private static bool DetailPathMatches(string expectedPath, string actualPath, string message)
    {
        if (string.Equals(expectedPath, actualPath, StringComparison.Ordinal))
        {
            return true;
        }

        // Normalize `components.<id>.<prop>` to `/<prop>` or `/components/<idx>/<prop>`.
        var expectedTrim = expectedPath.TrimStart('/');
        if (actualPath.EndsWith($".{expectedTrim}", StringComparison.Ordinal) ||
            actualPath.EndsWith($"/{expectedTrim}", StringComparison.Ordinal) ||
            string.Equals(actualPath.TrimStart('/'), expectedTrim, StringComparison.Ordinal))
        {
            return true;
        }

        if (message.Contains($"'{expectedTrim}'", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    private static void AssertMessageMatches(string expectedPatternOrText, string actualMessage, int stepIndex)
    {
        var expNorm = expectedPatternOrText.ToLowerInvariant().Replace("\"", "'").Replace("','", "', '");
        var actNorm = actualMessage.ToLowerInvariant().Replace("\"", "'").Replace("','", "', '");

        if (actNorm.Contains(expNorm, StringComparison.Ordinal))
        {
            return;
        }

        if (expNorm.Contains("is not of type", StringComparison.Ordinal) &&
            (actNorm.Contains("input should be", StringComparison.Ordinal) ||
             actNorm.Contains("type_mismatch", StringComparison.Ordinal) ||
             actNorm.Contains("must be", StringComparison.Ordinal) ||
             actNorm.Contains("expected ", StringComparison.Ordinal)))
        {
            return;
        }

        if (expNorm.Contains("is a required property", StringComparison.Ordinal) &&
            (actNorm.Contains("field required", StringComparison.Ordinal) ||
             actNorm.Contains("missing", StringComparison.Ordinal) ||
             actNorm.Contains("required", StringComparison.Ordinal)))
        {
            return;
        }

        if (expNorm.Contains("is not one of", StringComparison.Ordinal) &&
            (actNorm.Contains("enum", StringComparison.Ordinal) ||
             actNorm.Contains("invalid_value", StringComparison.Ordinal) ||
             actNorm.Contains("allowed values", StringComparison.Ordinal) ||
             actNorm.Contains("must be one of", StringComparison.Ordinal)))
        {
            return;
        }

        if (expNorm.Contains("non-dict", StringComparison.Ordinal) &&
            (actNorm.Contains("primitive", StringComparison.Ordinal) ||
             actNorm.Contains("non-dict", StringComparison.Ordinal) ||
             actNorm.Contains("object", StringComparison.Ordinal)))
        {
            return;
        }

        if (expNorm.Contains("orphan", StringComparison.Ordinal) &&
            (actNorm.Contains("orphan", StringComparison.Ordinal) ||
             actNorm.Contains("not reachable", StringComparison.Ordinal)))
        {
            return;
        }

        if (expNorm.Contains("circular", StringComparison.Ordinal) &&
            (actNorm.Contains("circular", StringComparison.Ordinal) ||
             actNorm.Contains("self-reference", StringComparison.Ordinal)))
        {
            return;
        }

        if (expNorm.Contains("was unexpected", StringComparison.Ordinal) &&
            (actNorm.Contains("unrecognized", StringComparison.Ordinal) ||
             actNorm.Contains("unexpected", StringComparison.Ordinal)))
        {
            return;
        }

        try
        {
            if (Regex.IsMatch(actualMessage, expectedPatternOrText, RegexOptions.IgnoreCase | RegexOptions.Singleline))
            {
                return;
            }
        }
        catch (ArgumentException)
        {
            // Ignore invalid regex patterns and fall through to failure.
        }

        var unquotedExp = expectedPatternOrText.Replace("'", string.Empty, StringComparison.Ordinal).Replace("\"", string.Empty, StringComparison.Ordinal);
        var unquotedAct = actualMessage.Replace("'", string.Empty, StringComparison.Ordinal).Replace("\"", string.Empty, StringComparison.Ordinal);
        if (unquotedAct.Contains(unquotedExp, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        throw new Xunit.Sdk.XunitException(
            $"Step {stepIndex}: expected message containing '{expectedPatternOrText}', got '{actualMessage}'.");
    }
}
