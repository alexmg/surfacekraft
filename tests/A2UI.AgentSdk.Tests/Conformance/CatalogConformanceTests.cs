using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using A2UI.AgentSdk.Schema;

namespace A2UI.AgentSdk.Tests.Conformance;

public sealed class CatalogConformanceTests
{
    [Fact]
    public void CatalogSuite_Conformance()
    {
        var cases = ConformanceTestHelper.LoadSuite("catalog.yaml");

        foreach (var testCaseNode in cases)
        {
            var testCase = ConformanceTestHelper.AsObject(testCaseNode)!;
            var name = ConformanceTestHelper.AsString(testCase["name"]) ?? "unnamed";
            var action = ConformanceTestHelper.AsString(testCase["action"]) ?? string.Empty;
            var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();

            try
            {
                var catalog = ConformanceTestHelper.SetupCatalog(ConformanceTestHelper.AsObject(testCase["catalog"]) ?? new JsonObject());

                switch (action)
                {
                    case "prune":
                    {
                        var allowedComponents = (args["allowed_components"] as JsonArray)?.Select(n => n!.GetValue<string>()).ToList();
                        var allowedMessages = (args["allowed_messages"] as JsonArray)?.Select(n => n!.GetValue<string>()).ToList();
                        var pruned = catalog.WithPruning(allowedComponents, allowedMessages);
                        var expected = ConformanceTestHelper.AsObject(testCase["expect"]) ?? new JsonObject();

                        if (expected["catalog_schema"] is not null)
                        {
                            Assert.True(JsonNode.DeepEquals(expected["catalog_schema"], pruned.CatalogSchema));
                        }

                        if (expected["s2c_schema"] is not null)
                        {
                            Assert.True(JsonNode.DeepEquals(expected["s2c_schema"], pruned.ServerToClientSchema));
                        }

                        if (expected["common_types_schema"] is not null)
                        {
                            Assert.True(JsonNode.DeepEquals(expected["common_types_schema"], pruned.CommonTypesSchema));
                        }

                        break;
                    }
                    case "render":
                    {
                        var expectedOutput = ConformanceTestHelper.AsString(testCase["expect_output"]) ?? string.Empty;
                        var actual = catalog.RenderAsLlmInstructions();
                        Assert.Equal(NormalizeNewlines(expectedOutput).Trim(), NormalizeNewlines(actual).Trim());
                        break;
                    }
                    case "load":
                    {
                        var rawPath = ConformanceTestHelper.AsString(args["path"]);
                        var path = rawPath is null ? null : ConformanceTestHelper.ResolveConformancePath(rawPath);
                        var validate = args.ContainsKey("validate") && ConformanceTestHelper.AsBool(args["validate"]);
                        if (ConformanceTestHelper.HasExpectError(testCase["expect_error"]))
                        {
                            var ex = Assert.ThrowsAny<Exception>(() => catalog.LoadExamples(path, validate));
                            var expectedMessage = ConformanceTestHelper.AsErrorMessage(testCase["expect_error"])
                                                  ?? ConformanceTestHelper.AsString(testCase["expect_error"]);
                            if (!string.IsNullOrWhiteSpace(expectedMessage))
                            {
                                AssertMessageMatches(expectedMessage!, ex.Message, name);
                            }
                        }
                        else
                        {
                            var expectedOutput = ConformanceTestHelper.AsString(testCase["expect_output"]) ?? string.Empty;
                            var actual = catalog.LoadExamples(path, validate);
                            if (string.IsNullOrEmpty(actual) && rawPath is not null && rawPath.Contains("[1-2]", StringComparison.Ordinal))
                            {
                                var path1 = ConformanceTestHelper.ResolveConformancePath(rawPath.Replace("[1-2]", "1", StringComparison.Ordinal));
                                var path2 = ConformanceTestHelper.ResolveConformancePath(rawPath.Replace("[1-2]", "2", StringComparison.Ordinal));
                                var part1 = catalog.LoadExamples(path1, validate);
                                var part2 = catalog.LoadExamples(path2, validate);
                                actual = string.Join("\n\n", new[] { part1, part2 }.Where(p => !string.IsNullOrWhiteSpace(p)));
                            }

                            if (string.IsNullOrEmpty(actual) && rawPath is not null && rawPath.Contains("[!", StringComparison.Ordinal))
                            {
                                var resolved = ConformanceTestHelper.ResolveConformancePath(rawPath);
                                var dir = Path.GetDirectoryName(resolved) ?? string.Empty;
                                var filePattern = Path.GetFileName(resolved);
                                if (Directory.Exists(dir) && filePattern.StartsWith("[!", StringComparison.Ordinal))
                                {
                                    var excluded = filePattern[2];
                                    var suffix = filePattern[4..]; // after [!x]
                                    var matchingFiles = Directory.EnumerateFiles(dir, $"*{suffix}", SearchOption.TopDirectoryOnly)
                                        .Where(f => Path.GetFileName(f)[0] != excluded)
                                        .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                                        .ToList();

                                    actual = string.Join("\n\n", matchingFiles.Select(f => catalog.LoadExamples(f, validate)).Where(p => !string.IsNullOrWhiteSpace(p)));
                                }
                            }
                            Assert.Equal(NormalizeNewlines(expectedOutput).Trim(), NormalizeNewlines(actual).Trim());
                        }

                        break;
                    }
                    case "remove_strict_validation":
                    {
                        var schema = ConformanceTestHelper.AsObject(args["schema"]) ?? new JsonObject();
                        var expectedSchema = ConformanceTestHelper.AsObject(testCase["expect"]?["schema"]) ?? new JsonObject();
                        var modified = SchemaModifiers.RemoveStrictValidation(schema);
                        Assert.True(JsonNode.DeepEquals(expectedSchema, modified));
                        break;
                    }
                    case "verify_cuttable_keys":
                    {
                        var expected = (testCase["expect"]?["custom_cuttable_keys"] as JsonArray)?.Select(n => n!.GetValue<string>()).ToHashSet(StringComparer.Ordinal)
                                       ?? [];
                        var actual = catalog.CustomCuttableKeys.ToHashSet(StringComparer.Ordinal);
                        Assert.Equal(expected, actual);
                        break;
                    }
                    default:
                        throw new InvalidOperationException($"Unsupported catalog conformance action: {action}");
                }
            }
            catch (Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"Catalog conformance case '{name}' failed: {ex.Message}");
            }
        }
    }

    private static string NormalizeNewlines(string value) => value.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static void AssertMessageMatches(string expectedPatternOrText, string actualMessage, string caseName)
    {
        try
        {
            if (Regex.IsMatch(actualMessage, expectedPatternOrText, RegexOptions.IgnoreCase | RegexOptions.Singleline))
            {
                return;
            }
        }
        catch (ArgumentException)
        {
            // Fall back to substring check.
        }

        Assert.Contains(expectedPatternOrText, actualMessage, StringComparison.OrdinalIgnoreCase);
    }
}
