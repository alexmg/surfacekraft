using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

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
                if (testCase["catalog"] is null)
                {
                    // Multi-catalog v1.0 streaming cases are covered by DirectJsonResponseStreamConformanceTests (direct_json/response_streaming.yaml).
                    continue;
                }

                var catalog = SetupCatalog(testCase["catalog"]!);
                var disableValNode = ConformanceTestHelper.GetProp(testCase, "disable_validation");
                var disableVal = disableValNode is not null && ConformanceTestHelper.AsBool(disableValNode);
                var parser = A2uiStreamParser.Create(catalog, disableVal);

                var steps = testCase["steps"] as JsonArray ?? new JsonArray();

                foreach (var stepNode in steps)
                {
                    var step = ConformanceTestHelper.AsObject(stepNode)!;
                    var input = ConformanceTestHelper.AsString(step["input"]) ?? "";
                    var expectError = ConformanceTestHelper.AsErrorMessage(ConformanceTestHelper.GetProp(step, "expect_error"))
                                     ?? ConformanceTestHelper.AsErrorMessage(ConformanceTestHelper.GetProp(testCase, "expect_error"));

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

    private static A2uiCatalog SetupCatalog(JsonNode catalogNode) =>
        ConformanceTestHelper.SetupCatalog((JsonObject)catalogNode);
}
