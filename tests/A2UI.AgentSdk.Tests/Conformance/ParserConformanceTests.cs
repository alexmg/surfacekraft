using System.Text.Json.Nodes;
using A2UI.AgentSdk.Parser;

namespace A2UI.AgentSdk.Tests.Conformance;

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
            var expectedError = ConformanceTestHelper.AsString(testCase["expect_error"]);

            try
            {
                switch (action)
                {
                    case "parse_full":
                    {
                        if (expectedError is not null)
                        {
                            var ex = Assert.ThrowsAny<Exception>(() => A2UI.AgentSdk.Parser.Parser.ParseResponseToParts(input));
                            Assert.Contains(expectedError, ex.Message, StringComparison.OrdinalIgnoreCase);
                            break;
                        }

                        var parts = A2UI.AgentSdk.Parser.Parser.ParseResponseToParts(input);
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
                        Assert.True(JsonNode.DeepEquals(expected, actual), $"Case '{name}' failed: fixed payload mismatch.");
                        break;
                    }
                    case "has_parts":
                    {
                        var expected = ConformanceTestHelper.AsBool(testCase["expect"]);
                        var actual = A2UI.AgentSdk.Parser.Parser.HasA2uiParts(input);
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
}
