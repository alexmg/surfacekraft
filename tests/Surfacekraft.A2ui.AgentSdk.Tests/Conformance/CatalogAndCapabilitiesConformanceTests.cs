using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.CatalogTransformers;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

public sealed class CatalogAndCapabilitiesConformanceTests
{
    [Fact]
    public void CatalogProvider_Conformance()
    {
        var cases = ConformanceTestHelper.LoadSuite("agent/catalog_provider.yaml");
        foreach (var testCaseNode in cases)
        {
            var testCase = ConformanceTestHelper.AsObject(testCaseNode)!;
            var name = ConformanceTestHelper.AsString(testCase["name"]) ?? "unnamed";
            var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();
            var expectErrorNode = ConformanceTestHelper.GetProp(testCase, "expect_error");

            var providerKind = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(args, "provider")) ?? "file_system";
            var catalogId = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(args, "catalog_id"));
            var protocolVersion = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(args, "protocol_version"));

            CatalogProvider CreateProvider()
            {
                if (providerKind == "file_system")
                {
                    var relPath = ConformanceTestHelper.AsString(args["path"])!;
                    var fullPath = ConformanceTestHelper.ResolveConformancePath(relPath);
                    return new FileSystemCatalogProvider(fullPath, protocolVersion, catalogId);
                }

                var doc = ConformanceTestHelper.GetProp(args, "catalog");
                return new InMemoryCatalogProvider(doc, protocolVersion, catalogId);
            }

            try
            {
                if (ConformanceTestHelper.HasExpectError(expectErrorNode))
                {
                    var ex = Assert.ThrowsAny<A2uiError>(() => CreateProvider().Load());
                    AssertErrorCategory(expectErrorNode, ex, name);
                }
                else
                {
                    var catalog = CreateProvider().Load();
                    var expect = ConformanceTestHelper.AsObject(testCase["expect"]) ?? new JsonObject();
                    AssertCatalogExpectations(catalog, expect, name);
                }
            }
            catch (Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"catalog_provider.yaml case '{name}' failed: {ex.Message}");
            }
        }
    }

    [Fact]
    public void CatalogTransformer_Conformance()
    {
        var cases = ConformanceTestHelper.LoadSuite("agent/catalog_transformer.yaml");
        foreach (var testCaseNode in cases)
        {
            var testCase = ConformanceTestHelper.AsObject(testCaseNode)!;
            var name = ConformanceTestHelper.AsString(testCase["name"]) ?? "unnamed";
            var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();
            var expect = ConformanceTestHelper.AsObject(testCase["expect"]) ?? new JsonObject();

            try
            {
                var relPath = ConformanceTestHelper.AsString(args["catalog"])!;
                var fullPath = ConformanceTestHelper.ResolveConformancePath(relPath);
                var rawDoc = JsonNode.Parse(File.ReadAllText(fullPath))!.AsObject();
                var baseCatalog = A2uiCatalog.FromJson(
                    rawDoc,
                    protocolVersion: ConformanceTestHelper.AsString(rawDoc["protocolVersion"]) ?? "1.0",
                    catalogId: ConformanceTestHelper.AsString(rawDoc["catalogId"]) ?? "conformance/default");

                var transformers = ParseTransformers(args["transformers"] as JsonArray);
                var config = new CatalogConfig(baseCatalog, transformers);
                var transformed = config.TransformedCatalog;

                AssertCatalogExpectations(transformed, expect, name);
            }
            catch (Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"catalog_transformer.yaml case '{name}' failed: {ex.Message}");
            }
        }
    }

    [Fact]
    public void RendererCapabilities_Conformance()
    {
        var cases = ConformanceTestHelper.LoadSuite("agent/renderer_capabilities.yaml");
        foreach (var testCaseNode in cases)
        {
            var testCase = ConformanceTestHelper.AsObject(testCaseNode)!;
            var name = ConformanceTestHelper.AsString(testCase["name"]) ?? "unnamed";
            var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();
            var version = ConformanceTestHelper.AsString(args["version"]) ?? "1.0";
            var metadata = args["metadata"];
            var expectErrorNode = ConformanceTestHelper.GetProp(testCase, "expect_error");

            try
            {
                if (ConformanceTestHelper.HasExpectError(expectErrorNode))
                {
                    var ex = Assert.ThrowsAny<A2uiError>(() =>
                        RendererCapabilities.ReadRendererCapabilities(metadata, version));
                    AssertErrorCategory(expectErrorNode, ex, name);
                }
                else
                {
                    var result = RendererCapabilities.ReadRendererCapabilities(metadata, version);
                    var expect = testCase["expect"];
                    if (expect is null)
                    {
                        Assert.Null(result);
                    }
                    else
                    {
                        Assert.NotNull(result);
                        Assert.True(
                            JsonNode.DeepEquals(expect, result),
                            $"Expected {expect.ToJsonString()}, got {result!.ToJsonString()}");
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"renderer_capabilities.yaml case '{name}' failed: {ex.Message}");
            }
        }
    }

    [Fact]
    public void CatalogResolution_Conformance()
    {
        var cases = ConformanceTestHelper.LoadSuite("agent/catalog_resolution.yaml");
        foreach (var testCaseNode in cases)
        {
            var testCase = ConformanceTestHelper.AsObject(testCaseNode)!;
            var name = ConformanceTestHelper.AsString(testCase["name"]) ?? "unnamed";
            var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();
            var expectErrorNode = ConformanceTestHelper.GetProp(testCase, "expect_error");

            try
            {
                var configs = ParseCatalogConfigs(args["catalogs"] as JsonArray);
                var rendererCapabilities = ConformanceTestHelper.GetProp(args, "renderer_capabilities");
                var acceptsInlineNode = ConformanceTestHelper.GetProp(args, "accepts_inline_catalogs");
                var acceptsInline = acceptsInlineNode is not null && ConformanceTestHelper.AsBool(acceptsInlineNode);

                if (ConformanceTestHelper.HasExpectError(expectErrorNode))
                {
                    var ex = Assert.ThrowsAny<A2uiError>(() =>
                        CatalogResolver.ResolveCatalogs(configs, rendererCapabilities, acceptsInline));
                    AssertErrorCategory(expectErrorNode, ex, name);
                }
                else
                {
                    var resolved = CatalogResolver.ResolveCatalogs(configs, rendererCapabilities, acceptsInline);
                    var expect = ConformanceTestHelper.AsObject(testCase["expect"]) ?? new JsonObject();
                    if (ConformanceTestHelper.GetProp(expect, "active_catalog_ids") is JsonArray expectedIdsArr)
                    {
                        var expectedIds = expectedIdsArr.Select(n => n!.GetValue<string>()).OrderBy(x => x, StringComparer.Ordinal).ToList();
                        var actualIds = resolved.Select(c => c.CatalogId).OrderBy(x => x, StringComparer.Ordinal).ToList();
                        Assert.Equal(expectedIds, actualIds);
                    }

                    if (expect["catalogs"] is JsonArray expectedCatalogs)
                    {
                        var byId = resolved.ToDictionary(c => c.CatalogId, StringComparer.Ordinal);
                        foreach (var expectedCatNode in expectedCatalogs.OfType<JsonObject>())
                        {
                            var catId = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(expectedCatNode, "catalog_id"))!;
                            Assert.True(byId.TryGetValue(catId, out var matched), $"Missing resolved catalog '{catId}'");
                            AssertCatalogExpectations(matched!, expectedCatNode, name);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"catalog_resolution.yaml case '{name}' failed: {ex.Message}");
            }
        }
    }

    [Fact]
    public void CoreCatalog_Conformance()
    {
        var cases = ConformanceTestHelper.LoadSuite("core/catalog.yaml");
        var repoRoot = ConformanceTestHelper.SubmoduleRoot;

        foreach (var testCaseNode in cases)
        {
            var testCase = ConformanceTestHelper.AsObject(testCaseNode)!;
            var name = ConformanceTestHelper.AsString(testCase["name"]) ?? "unnamed";
            var action = ConformanceTestHelper.AsString(testCase["action"]) ?? string.Empty;
            var expectErrorNode = ConformanceTestHelper.GetProp(testCase, "expect_error");

            try
            {
                switch (action)
                {
                    case "from_json":
                    {
                        var protocolVersion = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(testCase, "protocol_version"));
                        var catalogId = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(testCase, "catalog_id"));
                        var doc = LoadCatalogJsonFromCase(testCase, repoRoot);

                        if (ConformanceTestHelper.HasExpectError(expectErrorNode))
                        {
                            var ex = Assert.ThrowsAny<A2uiError>(() =>
                                A2uiCatalog.FromJson(doc, protocolVersion, catalogId));
                            AssertErrorCategory(expectErrorNode, ex, name);
                        }
                        else
                        {
                            var catalog = A2uiCatalog.FromJson(doc, protocolVersion, catalogId);
                            var expect = ConformanceTestHelper.AsObject(testCase["expect"]) ?? new JsonObject();
                            AssertCoreCatalogExpectations(catalog, expect, name);
                        }

                        break;
                    }

                    case "to_json":
                    {
                        var protocolVersion = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(testCase, "protocol_version"))!;
                        var catalog = BasicCatalog.BasicCatalog.GetCatalog(protocolVersion);
                        var expectRel = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(testCase, "expect_file"))!;
                        var expectPath = ResolveA2uiSubmodulePath(repoRoot, expectRel);
                        var expectedDoc = JsonNode.Parse(File.ReadAllText(expectPath))!.AsObject();
                        var actualDoc = catalog.ToJson();
                        AssertSchemaEquals(expectedDoc, actualDoc, name);
                        break;
                    }

                    case "round_trip":
                    {
                        var protocolVersion = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(testCase, "protocol_version"));
                        var catalogId = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(testCase, "catalog_id"));
                        var originalDoc = LoadCatalogJsonFromCase(testCase, repoRoot);
                        var catalog = A2uiCatalog.FromJson(originalDoc, protocolVersion, catalogId);
                        var firstJson = catalog.ToJson();
                        var secondJson = catalog.ToJson();
                        AssertSchemaEquals(originalDoc, firstJson, name);
                        AssertSchemaEquals(firstJson, secondJson, name);
                        break;
                    }

                    case "validation_schema":
                    {
                        var protocolVersion = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(testCase, "protocol_version"));
                        var catalogId = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(testCase, "catalog_id"));
                        var doc = LoadCatalogJsonFromCase(testCase, repoRoot);
                        var catalog = A2uiCatalog.FromJson(doc, protocolVersion, catalogId);
                        var expectRel = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(testCase, "expect_file"))!;
                        var expectPath = ResolveA2uiSubmodulePath(repoRoot, expectRel);
                        var expectedSchema = JsonNode.Parse(File.ReadAllText(expectPath))!.AsObject();
                        var actualSchema = catalog.ValidationSchema;
                        AssertSchemaEquals(expectedSchema, actualSchema, name);
                        break;
                    }

                    case "derive":
                    {
                        var protocolVersion = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(testCase, "protocol_version"));
                        var catalogId = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(testCase, "catalog_id"));
                        var doc = LoadCatalogJsonFromCase(testCase, repoRoot);
                        var sourceCatalog = A2uiCatalog.FromJson(doc, protocolVersion, catalogId);
                        var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();
                        var targetCatalogId = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(args, "catalog_id"))!;
                        var instructions = ConformanceTestHelper.AsString(args["instructions"]);
                        var compsArg = ParseDeriveEntries(args["components"] as JsonArray);
                        var fnsArg = ParseDeriveEntries(args["functions"] as JsonArray);

                        if (ConformanceTestHelper.HasExpectError(expectErrorNode))
                        {
                            var ex = Assert.ThrowsAny<A2uiError>(() =>
                                sourceCatalog.Derive(targetCatalogId, compsArg, fnsArg, instructions));
                            AssertErrorCategory(expectErrorNode, ex, name);
                        }
                        else
                        {
                            var derived = sourceCatalog.Derive(targetCatalogId, compsArg, fnsArg, instructions);
                            var expect = ConformanceTestHelper.AsObject(testCase["expect"]) ?? new JsonObject();
                            AssertCoreCatalogExpectations(derived, expect, name);
                        }

                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"core/catalog.yaml case '{name}' failed: {ex.Message}");
            }
        }
    }

    private static List<CatalogTransformer>? ParseTransformers(JsonArray? arr)
    {
        if (arr is null)
        {
            return null;
        }

        var list = new List<CatalogTransformer>();
        foreach (var item in arr.OfType<JsonObject>())
        {
            if (item.TryGetPropertyValue("component_pruning", out var compNode))
            {
                var names = (compNode as JsonArray)?.Select(n => n!.GetValue<string>()).ToList();
                list.Add(new ComponentPruningTransformer(names));
            }
            else if (item.TryGetPropertyValue("function_pruning", out var fnNode))
            {
                var names = (fnNode as JsonArray)?.Select(n => n!.GetValue<string>()).ToList();
                list.Add(new FunctionPruningTransformer(names));
            }
        }

        return list;
    }

    private static List<CatalogConfig> ParseCatalogConfigs(JsonArray? arr)
    {
        if (arr is null)
        {
            return [];
        }

        var list = new List<CatalogConfig>();
        foreach (var item in arr.OfType<JsonObject>())
        {
            var relPath = ConformanceTestHelper.AsString(item["catalog"])!;
            var fullPath = ConformanceTestHelper.ResolveConformancePath(relPath);
            var transformers = ParseTransformers(item["transformers"] as JsonArray);
            list.Add(CatalogConfig.FromPath(fullPath, transformers));
        }

        return list;
    }

    private static List<object>? ParseDeriveEntries(JsonArray? arr)
    {
        if (arr is null)
        {
            return null;
        }

        var result = new List<object>();
        foreach (var item in arr)
        {
            if (item is JsonValue val && val.TryGetValue<string>(out var str))
            {
                result.Add(str);
            }
            else if (item is JsonObject obj)
            {
                result.Add(obj.DeepClone());
            }
        }

        return result;
    }

    private static JsonObject LoadCatalogJsonFromCase(JsonObject testCase, string repoRoot)
    {
        if (testCase["catalog"] is JsonObject inlineCatalog)
        {
            return (JsonObject)inlineCatalog.DeepClone();
        }

        var relPath = ConformanceTestHelper.AsString(ConformanceTestHelper.GetProp(testCase, "catalog_path"))
            ?? throw new InvalidOperationException("Missing catalog or catalogPath");
        var fullPath = ResolveA2uiSubmodulePath(repoRoot, relPath);
        return JsonNode.Parse(File.ReadAllText(fullPath))!.AsObject();
    }

    private static string ResolveA2uiSubmodulePath(string repoRoot, string relativePath)
    {
        var normalized = relativePath.Replace('/', Path.DirectorySeparatorChar);
        var candidate1 = Path.Combine(repoRoot, "A2UI", normalized);
        if (File.Exists(candidate1))
        {
            return candidate1;
        }

        return ConformanceTestHelper.ResolveConformancePath(relativePath);
    }

    private static void AssertCatalogExpectations(A2uiCatalog catalog, JsonObject expect, string caseName)
    {
        if (ConformanceTestHelper.GetProp(expect, "catalog_id") is JsonValue expectedIdVal &&
            expectedIdVal.TryGetValue<string>(out var expectedId))
        {
            Assert.Equal(expectedId, catalog.CatalogId);
        }

        if (ConformanceTestHelper.GetProp(expect, "protocol_version") is JsonValue expectedVerVal &&
            expectedVerVal.TryGetValue<string>(out var expectedVer))
        {
            Assert.Equal(
                A2uiVersionExtensions.ToCanonicalVersion(expectedVer) ?? expectedVer,
                catalog.ProtocolVersion);
        }

        if (expect["components"] is JsonArray expectedComps)
        {
            var expectedList = expectedComps.Select(n => n!.GetValue<string>()).ToList();
            var actualList = catalog.Components.Keys.ToList();
            Assert.Equal(expectedList, actualList);
        }

        if (expect["functions"] is JsonArray expectedFns)
        {
            var expectedList = expectedFns.Select(n => n!.GetValue<string>()).ToList();
            var actualList = catalog.Functions.Keys.ToList();
            Assert.Equal(expectedList, actualList);
        }
    }

    private static void AssertCoreCatalogExpectations(A2uiCatalog catalog, JsonObject expect, string caseName)
    {
        AssertCatalogExpectations(catalog, expect, caseName);

        if (expect["components"] is JsonObject expectedCompsMap)
        {
            Assert.Equal(expectedCompsMap.Count, catalog.Components.Count);
            foreach (var kv in expectedCompsMap)
            {
                Assert.True(catalog.Components.TryGetValue(kv.Key, out var comp), $"Missing component '{kv.Key}'");
                if (kv.Value is JsonObject expectedCompObj)
                {
                    foreach (var propKv in expectedCompObj)
                    {
                        if (propKv.Key == "allowedParents")
                        {
                            var expectedParents = (propKv.Value as JsonArray)?.Select(n => n!.GetValue<string>()).ToList();
                            Assert.Equal(expectedParents, comp!.AllowedParents);
                        }
                        else if (propKv.Key == "allowedChildren")
                        {
                            var expectedChildren = (propKv.Value as JsonArray)?.Select(n => n!.GetValue<string>()).ToList();
                            Assert.Equal(expectedChildren, comp!.AllowedChildren);
                        }
                        else
                        {
                            Assert.True(
                                JsonNode.DeepEquals(propKv.Value, comp!.Schema[propKv.Key]),
                                $"Component '{kv.Key}' property '{propKv.Key}' mismatch in '{caseName}'");
                        }
                    }
                }
            }
        }

        if (expect["functions"] is JsonObject expectedFnsMap)
        {
            Assert.Equal(expectedFnsMap.Count, catalog.Functions.Count);
            foreach (var kv in expectedFnsMap)
            {
                Assert.True(catalog.Functions.TryGetValue(kv.Key, out var fn), $"Missing function '{kv.Key}'");
                if (kv.Value is JsonObject expectedFnObj)
                {
                    if (expectedFnObj.TryGetPropertyValue("returnType", out var rtNode) && rtNode is not null)
                    {
                        Assert.Equal(rtNode.GetValue<string>(), fn!.ReturnType);
                    }

                    if (expectedFnObj.TryGetPropertyValue("allowedCallers", out var acNode) && acNode is not null)
                    {
                        Assert.Equal(acNode.GetValue<string>(), fn!.AllowedCallers);
                    }

                    if (expectedFnObj.TryGetPropertyValue("requiresUserActivation", out var ruaNode) && ruaNode is not null)
                    {
                        Assert.Equal(ruaNode.GetValue<bool>(), fn!.RequiresUserActivation);
                    }
                }
            }
        }

        if (expect.TryGetPropertyValue("instructions", out var instNode) && instNode is not null)
        {
            Assert.Equal(instNode.GetValue<string>(), catalog.Instructions);
        }

        if (expect["theme"] is JsonObject expectedTheme)
        {
            AssertSchemaEquals(expectedTheme, catalog.ThemeSchema, caseName);
        }

        if (ConformanceTestHelper.GetProp(expect, "absent_keys") is JsonArray absentKeys)
        {
            var doc = catalog.ToJson();
            foreach (var keyNode in absentKeys)
            {
                var key = keyNode!.GetValue<string>();
                Assert.False(doc.ContainsKey(key), $"Expected key '{key}' to be absent in ToJson() for '{caseName}'");
            }
        }

        if (ConformanceTestHelper.GetProp(expect, "component_metadata") is JsonObject expectedMetadataMap)
        {
            foreach (var kv in expectedMetadataMap)
            {
                var comp = catalog.GetComponent(kv.Key);
                Assert.NotNull(comp);
                if (kv.Value is null)
                {
                    Assert.Null(comp!.Metadata);
                }
                else
                {
                    Assert.NotNull(comp!.Metadata);
                    AssertSchemaEquals(kv.Value, comp.Metadata!, caseName);
                }
            }
        }

        if (ConformanceTestHelper.GetProp(expect, "self_contained") is JsonValue scVal &&
            scVal.TryGetValue<bool>(out var selfContained) && selfContained)
        {
            var valSchema = catalog.ValidationSchema;
            AssertSelfContainedRefs(valSchema, valSchema, caseName);
        }
    }

    private static void AssertSelfContainedRefs(JsonNode? node, JsonObject rootSchema, string caseName)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj.TryGetPropertyValue("$ref", out var refNode) &&
                    refNode is JsonValue val &&
                    val.TryGetValue<string>(out var refStr))
                {
                    Assert.True(
                        refStr.StartsWith("#/", StringComparison.Ordinal),
                        $"Non-local $ref '{refStr}' in ValidationSchema for '{caseName}'");
                }

                foreach (var kv in obj)
                {
                    AssertSelfContainedRefs(kv.Value, rootSchema, caseName);
                }

                break;

            case JsonArray arr:
                foreach (var item in arr)
                {
                    AssertSelfContainedRefs(item, rootSchema, caseName);
                }

                break;
        }
    }

    private static void AssertSchemaEquals(JsonNode? expected, JsonNode? actual, string caseName)
    {
        var normExpected = NormalizeSchemaNode(expected);
        var normActual = NormalizeSchemaNode(actual);
        Assert.True(
            JsonNode.DeepEquals(normExpected, normActual),
            $"Schema mismatch in '{caseName}':\nExpected: {normExpected?.ToJsonString()}\nActual:   {normActual?.ToJsonString()}");
    }

    private static JsonNode? NormalizeSchemaNode(JsonNode? node, string? parentKey = null)
    {
        switch (node)
        {
            case JsonObject obj:
                var sorted = new JsonObject();
                foreach (var kv in obj.OrderBy(k => k.Key, StringComparer.Ordinal))
                {
                    sorted[kv.Key] = NormalizeSchemaNode(kv.Value, kv.Key);
                }

                return sorted;

            case JsonArray arr:
                var items = arr.Select(x => NormalizeSchemaNode(x)).ToList();
                if (parentKey is "required" or "enum")
                {
                    items = items.OrderBy(x => x?.ToJsonString() ?? string.Empty, StringComparer.Ordinal).ToList();
                }

                return new JsonArray(items.ToArray());

            default:
                return node?.DeepClone();
        }
    }

    private static void AssertErrorCategory(JsonNode? expectErrorNode, A2uiError ex, string caseName)
    {
        if (expectErrorNode is not JsonObject errObj)
        {
            return;
        }

        var category = ConformanceTestHelper.AsString(errObj["category"]);
        if (!string.IsNullOrEmpty(category))
        {
            switch (category)
            {
                case "CatalogError":
                    Assert.IsAssignableFrom<A2uiCatalogError>(ex);
                    break;
                case "ValidationError":
                    Assert.IsAssignableFrom<A2uiValidationError>(ex);
                    break;
                case "ParseError":
                    Assert.IsAssignableFrom<A2uiParseError>(ex);
                    break;
            }
        }

        var message = ConformanceTestHelper.AsString(errObj["message"]);
        if (!string.IsNullOrEmpty(message))
        {
            var matched = ex.Message.Contains(message, StringComparison.OrdinalIgnoreCase);
            if (!matched)
            {
                try
                {
                    matched = System.Text.RegularExpressions.Regex.IsMatch(
                        ex.Message,
                        message,
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase |
                        System.Text.RegularExpressions.RegexOptions.Singleline);
                }
                catch (ArgumentException)
                {
                    // Treat invalid regex patterns as literal substrings only.
                }
            }

            Assert.True(matched, $"Expected error message matching '{message}' for '{caseName}', got '{ex.Message}'.");
        }
    }
}
