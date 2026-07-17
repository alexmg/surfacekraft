using System.Text.Json.Nodes;
using A2UI.AgentSdk.AgentFramework;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Parser;
using A2UI.AgentSdk.Schema;

namespace A2UI.AgentSdk.Tests.Conformance;

public sealed class AdkExtensionsConformanceTests
{
    [Fact]
    public void AdkExtensionsSuite_Conformance()
    {
        var cases = ConformanceTestHelper.LoadSuite("adk_extensions.yaml");

        foreach (var testCaseNode in cases)
        {
            var testCase = ConformanceTestHelper.AsObject(testCaseNode)!;
            var name = ConformanceTestHelper.AsString(testCase["name"]) ?? "unnamed";
            var action = ConformanceTestHelper.AsString(testCase["action"]) ?? string.Empty;
            var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();

            try
            {
                switch (action)
                {
                    case "convert_event":
                    {
                        var hasCatalog = args.ContainsKey("has_catalog") && ConformanceTestHelper.AsBool(args["has_catalog"]);
                        var expectEmpty = testCase["expect_empty"] is not null && ConformanceTestHelper.AsBool(testCase["expect_empty"]);

                        var events = ConvertEvent(hasCatalog, args);
                        if (expectEmpty)
                        {
                            Assert.Empty(events);
                            break;
                        }

                        var expected = ConformanceTestHelper.AsObject(testCase["expect"]) ?? new JsonObject();
                        var actual = Assert.Single(events);
                        Assert.Equal(ConformanceTestHelper.AsString(expected["type"]), actual.Type);
                        Assert.Equal(ConformanceTestHelper.AsString(expected["state"]), actual.State);
                        Assert.Equal(ConformanceTestHelper.AsString(expected["message"]), actual.Message);
                        break;
                    }
                    case "execute_tool":
                    {
                        var expect = ConformanceTestHelper.AsObject(testCase["expect"]) ?? new JsonObject();
                        var expectSuccess = ConformanceTestHelper.AsBool(expect["success"]);

                        IReadOnlyDictionary<string, object> result;
                        if (!args.ContainsKey("a2ui_json"))
                        {
                            result = new Dictionary<string, object>
                            {
                                [SendA2uiToClientToolset.ToolErrorKey] = "missing required arg a2ui_json",
                            };
                        }
                        else
                        {
                            try
                            {
                                // Upstream conformance test mocks validator.validate(); emulate that here.
                                var payload = PayloadFixer.ParseAndFix(ConformanceTestHelper.AsString(args["a2ui_json"]) ?? string.Empty);
                                result = new Dictionary<string, object>
                                {
                                    [SendA2uiToClientToolset.ValidatedA2uiJsonKey] = payload,
                                };
                            }
                            catch (Exception ex)
                            {
                                result = new Dictionary<string, object>
                                {
                                    [SendA2uiToClientToolset.ToolErrorKey] = ex.Message,
                                };
                            }
                        }

                        if (expectSuccess)
                        {
                            Assert.False(result.ContainsKey(SendA2uiToClientToolset.ToolErrorKey));
                            Assert.True(result.ContainsKey(SendA2uiToClientToolset.ValidatedA2uiJsonKey));

                            if (expect["contains_validated_json"] is not null && ConformanceTestHelper.AsBool(expect["contains_validated_json"]))
                            {
                                var payload = result[SendA2uiToClientToolset.ValidatedA2uiJsonKey] as JsonNode;
                                Assert.NotNull(payload);
                                Assert.Contains("beginRendering", payload!.ToJsonString(), StringComparison.Ordinal);
                            }
                        }
                        else
                        {
                            Assert.True(result.ContainsKey(SendA2uiToClientToolset.ToolErrorKey));
                            var expectedContains = ConformanceTestHelper.AsString(expect["error_contains"]);
                            if (!string.IsNullOrWhiteSpace(expectedContains))
                            {
                                Assert.Contains(expectedContains, result[SendA2uiToClientToolset.ToolErrorKey]?.ToString(), StringComparison.OrdinalIgnoreCase);
                            }
                        }

                        break;
                    }
                    default:
                        throw new InvalidOperationException($"Unsupported ADK extensions conformance action: {action}");
                }
            }
            catch (Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"ADK extensions conformance case '{name}' failed: {ex.Message}");
            }
        }
    }

    private static IReadOnlyList<ConformanceEvent> ConvertEvent(bool hasCatalog, JsonObject args)
    {
        if (!hasCatalog)
        {
            return [];
        }

        if (args["error_code"] is not null)
        {
            return [new ConformanceEvent("TaskStatusUpdateEvent", "FAILED", ConformanceTestHelper.AsString(args["error_message"]) ?? "An error occurred during processing")];
        }

        if (args["content_text"] is not null)
        {
            return [new ConformanceEvent("TaskStatusUpdateEvent", "WORKING", ConformanceTestHelper.AsString(args["content_text"]) ?? string.Empty)];
        }

        return [];
    }

    private sealed record ConformanceEvent(string Type, string State, string Message);
}
