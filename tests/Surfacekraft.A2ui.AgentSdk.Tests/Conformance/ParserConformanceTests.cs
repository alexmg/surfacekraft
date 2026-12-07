using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Parser;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

public sealed class ParserConformanceTests
{
    [Fact]
    public void ParserSuite_Conformance()
    {
        var cases = ConformanceTestHelper.LoadSuite("parser.yaml");

        foreach (var testCaseNode in cases)
        {
            var testCase = ConformanceTestHelper.AsObject(testCaseNode)!;
            var name = ConformanceTestHelper.AsString(testCase["name"]) ?? "unnamed";
            var action = ConformanceTestHelper.AsString(testCase["action"]) ?? "parse_full";
            var input = ConformanceTestHelper.AsString(testCase["input"]) ?? string.Empty;
            var expectedError = ConformanceTestHelper.AsErrorMessage(ConformanceTestHelper.GetProp(testCase, "expect_error"));

            try
            {
                switch (action)
                {
                    case "parse_full":
                    {
                        if (expectedError is not null)
                        {
                            var ex = Assert.ThrowsAny<Exception>(() => Surfacekraft.A2ui.AgentSdk.Parser.A2uiResponseParser.ParseResponseToParts(input));
                            Assert.Contains(expectedError, ex.Message, StringComparison.OrdinalIgnoreCase);
                            break;
                        }

                        var parts = Surfacekraft.A2ui.AgentSdk.Parser.A2uiResponseParser.ParseResponseToParts(input);
                        var expected = ConformanceTestHelper.AsArray(testCase["expect"])!;
                        Assert.Equal(expected.Count, parts.Count);
                        for (var i = 0; i < expected.Count; i++)
                        {
                            var expectedPart = ConformanceTestHelper.AsObject(expected[i])!;
                            var expectedText = ConformanceTestHelper.AsString(expectedPart["text"]) ?? string.Empty;
                            Assert.Equal(expectedText.Trim(), parts[i].Text.Trim());

                            var expectedA2ui = ConformanceTestHelper.AsArray(expectedPart["a2ui"]);
                            if (expectedA2ui is null)
                            {
                                Assert.Null(parts[i].A2uiJson);
                            }
                            else
                            {
                                Assert.NotNull(parts[i].A2uiJson);
                                Assert.True(JsonNode.DeepEquals(expectedA2ui, parts[i].A2uiJson),
                                    $"Case '{name}' failed: expected a2ui payload mismatch.");
                            }
                        }

                        break;
                    }
                    case "fix_payload":
                    {
                        if (expectedError is not null)
                        {
                            var ex = Assert.ThrowsAny<Exception>(() => PayloadFixer.ParseAndFix(input));
                            Assert.Contains(expectedError, ex.Message, StringComparison.OrdinalIgnoreCase);
                            break;
                        }

                        var actual = PayloadFixer.ParseAndFix(input);
                        var expected = ConformanceTestHelper.AsArray(testCase["expect"])!;
                        var normalizedExpected = NormalizeJson(expected);
                        var normalizedActual = NormalizeJson(actual);
                        Assert.True(
                            JsonNode.DeepEquals(normalizedExpected, normalizedActual),
                            $"Case '{name}' failed: fixed payload mismatch.\n" +
                            $"Expected: {normalizedExpected.ToJsonString(new JsonSerializerOptions { WriteIndented = true })}\n" +
                            $"Actual:   {normalizedActual.ToJsonString(new JsonSerializerOptions { WriteIndented = true })}");
                        break;
                    }
                    case "has_parts":
                    {
                        var expected = ConformanceTestHelper.AsBool(testCase["expect"]);
                        var actual = Surfacekraft.A2ui.AgentSdk.Parser.A2uiResponseParser.HasA2uiParts(input);
                        Assert.Equal(expected, actual);
                        break;
                    }
                    default:
                        throw new InvalidOperationException($"Unsupported parser conformance action: {action}");
                }
            }
            catch (Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"Parser conformance case '{name}' failed: {ex.Message}");
            }
        }
    }

    private static JsonNode NormalizeJson(JsonNode node) =>
        NormalizeNode(JsonNode.Parse(node.ToJsonString()) ?? throw new InvalidOperationException("Failed to normalize JSON."));

    private static JsonNode NormalizeNode(JsonNode node)
    {
        return node switch
        {
            JsonObject obj => NormalizeObject(obj),
            JsonArray array => NormalizeArray(array),
            JsonValue value when value.TryGetValue<string>(out var s) && TryConvertScalarString(s, out var scalar) => scalar,
            _ => node.DeepClone(),
        };
    }

    private static JsonObject NormalizeObject(JsonObject obj)
    {
        var result = new JsonObject();
        foreach (var kv in obj)
        {
            result[kv.Key] = kv.Value is null ? null : NormalizeNode(kv.Value).DeepClone();
        }

        return result;
    }

    private static JsonArray NormalizeArray(JsonArray array)
    {
        var result = new JsonArray();
        foreach (var item in array)
        {
            result.Add(item is null ? null : NormalizeNode(item).DeepClone());
        }

        return result;
    }

    private static bool TryConvertScalarString(string value, out JsonNode node)
    {
        if (bool.TryParse(value, out var boolValue))
        {
            node = JsonValue.Create(boolValue)!;
            return true;
        }

        if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var longValue))
        {
            node = JsonValue.Create(longValue)!;
            return true;
        }

        if (decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var decimalValue))
        {
            node = JsonValue.Create(decimalValue)!;
            return true;
        }

        node = JsonValue.Create(value)!;
        return false;
    }
}
