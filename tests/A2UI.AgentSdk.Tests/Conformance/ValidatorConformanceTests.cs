using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using A2UI.AgentSdk.Schema;

namespace A2UI.AgentSdk.Tests.Conformance;

public sealed class ValidatorConformanceTests
{
    [Fact]
    public void ValidatorSuite_Conformance()
    {
        var cases = ConformanceTestHelper.LoadSuite("validator.yaml");

        foreach (var testCaseNode in cases)
        {
            var testCase = ConformanceTestHelper.AsObject(testCaseNode)!;
            var name = ConformanceTestHelper.AsString(testCase["name"]) ?? "unnamed";
            var action = ConformanceTestHelper.AsString(testCase["action"]) ?? "validate";

            if (!string.Equals(action, "validate", StringComparison.Ordinal))
            {
                throw new Xunit.Sdk.XunitException($"Validator conformance case '{name}' has unsupported action '{action}'.");
            }

            try
            {
                var catalog = ConformanceTestHelper.SetupCatalog(ConformanceTestHelper.AsObject(testCase["catalog"]) ?? new JsonObject());
                var validator = new A2uiValidator(catalog);

                var steps = ConformanceTestHelper.AsArray(testCase["steps"]);
                if (steps is null)
                {
                    steps = new JsonArray
                    {
                        new JsonObject
                        {
                            ["payload"] = testCase["payload"]?.DeepClone(),
                            ["expect_error"] = testCase["expect_error"]?.DeepClone(),
                        },
                    };
                }

                for (var stepIndex = 0; stepIndex < steps.Count; stepIndex++)
                {
                    var stepNode = steps[stepIndex];
                    var step = ConformanceTestHelper.AsObject(stepNode) ?? new JsonObject();
                    var payload = step["payload"] ?? testCase["payload"];
                    if (payload is null)
                    {
                        throw new InvalidOperationException("Missing payload in validator conformance step.");
                    }

                    var expectError = step["expect_error"] ?? testCase["expect_error"];
                    if (ConformanceTestHelper.HasExpectError(expectError))
                    {
                        Exception? caught = null;
                        try
                        {
                            validator.Validate(payload);
                        }
                        catch (Exception ex)
                        {
                            caught = ex;
                        }

                        if (caught is null)
                        {
                            throw new Xunit.Sdk.XunitException(
                                $"Expected validation error at step {stepIndex} but none was thrown. Payload: {payload.ToJsonString()}");
                        }

                        var caughtEx = caught;
                        var expectedMessage = ConformanceTestHelper.AsErrorMessage(expectError)
                                              ?? (expectError is JsonValue ? ConformanceTestHelper.AsString(expectError) : null);
                        if (!string.IsNullOrWhiteSpace(expectedMessage))
                        {
                            AssertMessageMatches(expectedMessage!, caughtEx.Message, name);
                        }
                    }
                    else
                    {
                        validator.Validate(payload);
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"Validator conformance case '{name}' failed: {ex.Message}");
            }
        }
    }

    private static void AssertMessageMatches(string expectedPatternOrText, string actualMessage, string caseName)
    {
        if (expectedPatternOrText.Contains("is not of type 'string'", StringComparison.OrdinalIgnoreCase) &&
            actualMessage.Contains("cannot be converted", StringComparison.OrdinalIgnoreCase))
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
            // Fall through to substring matching.
        }

        var normalizedExpected = expectedPatternOrText.Replace("'", string.Empty, StringComparison.Ordinal);
        var normalizedActual = actualMessage.Replace("'", string.Empty, StringComparison.Ordinal);
        if (normalizedActual.Contains(normalizedExpected, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Assert.Contains(expectedPatternOrText, actualMessage, StringComparison.OrdinalIgnoreCase);
    }
}
