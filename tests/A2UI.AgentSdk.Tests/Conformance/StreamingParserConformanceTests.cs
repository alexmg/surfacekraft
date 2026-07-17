using System.Text.Json;
using System.Text.Json.Nodes;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Parser;
using A2UI.AgentSdk.Schema;

namespace A2UI.AgentSdk.Tests.Conformance;

public sealed class StreamingParserConformanceTests
{
    [Fact]
    public void StreamingParserSuite_Conformance()
    {
        var cases = ConformanceTestHelper.LoadSuite("streaming_parser.yaml");

        foreach (var testCaseNode in cases)
        {
            var testCase = ConformanceTestHelper.AsObject(testCaseNode)!;
            var name = ConformanceTestHelper.AsString(testCase["name"]) ?? "unnamed";

            try
            {
                var catalog = SetupCatalog(testCase["catalog"]!);
                var parser = A2uiStreamParser.Create(catalog);

                var steps = testCase["steps"] as JsonArray ?? new JsonArray();

                foreach (var stepNode in steps)
                {
                    var step = ConformanceTestHelper.AsObject(stepNode)!;
                    var input = ConformanceTestHelper.AsString(step["input"]) ?? "";
                    var expectError = ConformanceTestHelper.AsErrorMessage(step["expect_error"])
                                     ?? ConformanceTestHelper.AsErrorMessage(testCase["expect_error"]);

                    if (expectError is not null)
                    {
                        try
                        {
                            var ex = Assert.ThrowsAny<Exception>(() => parser.ProcessChunk(input));
                            Assert.Contains(expectError, ex.Message, StringComparison.OrdinalIgnoreCase);
                        }
                        catch (Xunit.Sdk.XunitException innerEx)
                        {
                            throw new Xunit.Sdk.XunitException($"Case '{name}': {innerEx.Message}");
                        }
                    }
                    else
                    {
                        var parts = parser.ProcessChunk(input);
                        var expected = ConformanceTestHelper.AsArray(step["expect"]) ?? new JsonArray();
                        AssertPartsMatch(name, parts, expected);
                    }
                }
            }
            catch (Exception ex) when (ex is not Xunit.Sdk.XunitException)
            {
                throw new Xunit.Sdk.XunitException($"Streaming parser conformance case '{name}' failed: {ex.Message}");
            }
        }
    }

    private static void AssertPartsMatch(string caseName, IReadOnlyList<ResponsePart> actual, JsonArray expected)
    {
        Assert.True(
            actual.Count == expected.Count,
            $"Case '{caseName}': Expected {expected.Count} parts but got {actual.Count}. " +
            $"Actual: {DescribeParts(actual)}");

        for (var i = 0; i < expected.Count; i++)
        {
            var expPart = ConformanceTestHelper.AsObject(expected[i])!;
            var expText = ConformanceTestHelper.AsString(expPart["text"]) ?? "";
            var expA2ui = ConformanceTestHelper.AsArray(expPart["a2ui"]);

            Assert.Equal(expText, actual[i].Text);

            if (expA2ui is null)
            {
                Assert.Null(actual[i].A2uiJson);
            }
            else
            {
                Assert.NotNull(actual[i].A2uiJson);
                Assert.True(
                    JsonNode.DeepEquals(expA2ui, actual[i].A2uiJson),
                    $"Case '{caseName}' part {i}: a2ui mismatch.\n" +
                    $"Expected: {expA2ui.ToJsonString(new JsonSerializerOptions { WriteIndented = true })}\n" +
                    $"Actual:   {actual[i].A2uiJson!.ToJsonString(new JsonSerializerOptions { WriteIndented = true })}");
            }
        }
    }

    private static string DescribeParts(IReadOnlyList<ResponsePart> parts)
    {
        var descriptions = parts.Select((p, i) =>
            $"[{i}] text='{p.Text}' a2ui={(p.A2uiJson is null ? "null" : p.A2uiJson.ToJsonString())}");
        return string.Join(", ", descriptions);
    }

    private static A2uiCatalog SetupCatalog(JsonNode catalogNode)
    {
        var catalog = (JsonObject)catalogNode;
        var versionStr = ConformanceTestHelper.AsString(catalog["version"]) ?? "0.8";
        var version = versionStr.TrimStart('0', '.') switch
        {
            "8" => A2uiVersion.V08,
            "0.8" => A2uiVersion.V08,
            "9" => A2uiVersion.V09,
            "0.9" => A2uiVersion.V09,
            _ => A2uiVersion.V08,
        };

        // Actually parse version string properly
        version = versionStr switch
        {
            "0.8" => A2uiVersion.V08,
            "0.9" => A2uiVersion.V09,
            "0.9.1" => A2uiVersion.V091,
            _ when versionStr.StartsWith("0.9", StringComparison.Ordinal) => A2uiVersion.V09,
            _ => A2uiVersion.V08,
        };

        var s2cSchemaNode = catalog["s2c_schema"];
        JsonObject s2cSchema;
        if (s2cSchemaNode is JsonValue s2cPath)
        {
            var path = s2cPath.GetValue<string>();
            s2cSchema = LoadJsonFile(path);
        }
        else
        {
            s2cSchema = (s2cSchemaNode as JsonObject) ?? new JsonObject();
        }

        var commonTypesNode = catalog["common_types_schema"];
        JsonObject commonTypesSchema;
        if (commonTypesNode is JsonValue ctPath)
        {
            var path = ctPath.GetValue<string>();
            commonTypesSchema = LoadJsonFile(path);
        }
        else
        {
            commonTypesSchema = (commonTypesNode as JsonObject) ?? new JsonObject();
        }

        var catalogSchemaNode = catalog["catalog_schema"];
        JsonObject catalogSchema;
        if (catalogSchemaNode is JsonValue csPath)
        {
            var path = csPath.GetValue<string>();
            catalogSchema = LoadJsonFile(path);
        }
        else
        {
            catalogSchema = (catalogSchemaNode as JsonObject) ?? new JsonObject();
        }

        var customCuttableKeys = new List<string>();
        if (catalog["custom_cuttable_keys"] is JsonArray cuttableKeys)
        {
            foreach (var keyNode in cuttableKeys)
            {
                if (keyNode is JsonValue keyValue && keyValue.TryGetValue<string>(out var key) && !string.IsNullOrWhiteSpace(key))
                {
                    customCuttableKeys.Add(key);
                }
            }
        }

        return new A2uiCatalog(version, "test_catalog", s2cSchema, commonTypesSchema, catalogSchema, customCuttableKeys);
    }

    private static JsonObject LoadJsonFile(string relativePath)
    {
        var fullPath = Path.Combine(ConformanceTestHelper.ConformanceDir, relativePath.Replace('/', Path.DirectorySeparatorChar));
        var json = File.ReadAllText(fullPath);
        return JsonNode.Parse(json) as JsonObject
               ?? throw new InvalidOperationException($"Failed to parse JSON file: {fullPath}");
    }
}
