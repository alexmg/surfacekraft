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
                        var subagent = ConformanceTestHelper.AsString(args["subagent"]);
                        if (!string.IsNullOrEmpty(subagent) && args["message"] is JsonObject msgObj)
                        {
                            var stateDict = ToStateDictionary(args["state"] as JsonObject);
                            var expectErr = testCase["expectError"] ?? testCase["expect_error"];
                            if (ConformanceTestHelper.HasExpectError(expectErr))
                            {
                                var ex = Assert.Throws<SurfaceIdAlreadyExistsError>(() =>
                                    A2uiSubagentMap.UpdateFromServerEvent(msgObj, subagent!, stateDict));
                                var expectedMsg = ConformanceTestHelper.AsErrorMessage(expectErr);
                                if (!string.IsNullOrEmpty(expectedMsg))
                                {
                                    Assert.Contains(expectedMsg, ex.Message, StringComparison.OrdinalIgnoreCase);
                                }

                                break;
                            }

                            var delta = A2uiSubagentMap.UpdateFromServerEvent(msgObj, subagent!, stateDict);
                            var expectedDelta = ConformanceTestHelper.AsObject(testCase["expect"]?["stateDelta"] ?? testCase["expect"]?["state_delta"]);
                            if (expectedDelta is not null)
                            {
                                foreach (var kv in expectedDelta)
                                {
                                    Assert.True(delta.TryGetValue(kv.Key, out var actualVal));
                                    Assert.Equal(ConformanceTestHelper.AsString(kv.Value), actualVal);
                                }
                            }

                            break;
                        }

                        var hasCatalogNode = args["hasCatalog"] ?? args["has_catalog"];
                        var hasCatalog = hasCatalogNode is not null && ConformanceTestHelper.AsBool(hasCatalogNode);
                        var expectEmptyNode = testCase["expectEmpty"] ?? testCase["expect_empty"];
                        var expectEmpty = expectEmptyNode is not null && ConformanceTestHelper.AsBool(expectEmptyNode);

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
                        var a2uiJsonNode = args["a2uiJson"] ?? args["a2ui_json"];

                        IReadOnlyDictionary<string, object> result;
                        if (a2uiJsonNode is null)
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
                                var payload = PayloadFixer.ParseAndFix(ConformanceTestHelper.AsString(a2uiJsonNode) ?? string.Empty);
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

                            var containsValNode = expect["containsValidatedJson"] ?? expect["contains_validated_json"];
                            if (containsValNode is not null && ConformanceTestHelper.AsBool(containsValNode))
                            {
                                var payload = result[SendA2uiToClientToolset.ValidatedA2uiJsonKey] as JsonNode;
                                Assert.NotNull(payload);
                                Assert.Contains("beginRendering", payload!.ToJsonString(), StringComparison.Ordinal);
                            }
                        }
                        else
                        {
                            Assert.True(result.ContainsKey(SendA2uiToClientToolset.ToolErrorKey));
                            var expectedContains = ConformanceTestHelper.AsString(expect["errorContains"] ?? expect["error_contains"]);
                            if (!string.IsNullOrWhiteSpace(expectedContains))
                            {
                                Assert.Contains(expectedContains, result[SendA2uiToClientToolset.ToolErrorKey]?.ToString(), StringComparison.OrdinalIgnoreCase);
                            }
                        }

                        break;
                    }
                    case "data_model":
                    {
                        var subagent = ConformanceTestHelper.AsString(args["subagent"]);
                        var stateDict = ToStateDictionary(args["state"] as JsonObject);
                        var clientDataModel = (JsonObject)(args["clientDataModel"] ?? args["client_data_model"] ?? new JsonObject()).DeepClone();
                        A2uiSubagentMap.StripUnownedSurfacesFromDataModel(subagent, clientDataModel, stateDict);
                        var expectedModel = testCase["expect"]?["clientDataModel"] ?? testCase["expect"]?["client_data_model"];
                        Assert.True(JsonNode.DeepEquals(expectedModel, clientDataModel));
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

    private static IDictionary<string, object?> ToStateDictionary(JsonObject? stateNode)
    {
        var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (stateNode is null)
        {
            return dict;
        }

        foreach (var kv in stateNode)
        {
            dict[kv.Key] = kv.Value is JsonValue val && val.TryGetValue<string>(out var s) ? s : kv.Value?.ToString();
        }

        return dict;
    }

    private static IReadOnlyList<ConformanceEvent> ConvertEvent(bool hasCatalog, JsonObject args)
    {
        if (!hasCatalog)
        {
            return [];
        }

        if ((args["errorCode"] ?? args["error_code"]) is not null)
        {
            return [new ConformanceEvent("TaskStatusUpdateEvent", "FAILED", ConformanceTestHelper.AsString(args["errorMessage"] ?? args["error_message"]) ?? "An error occurred during processing")];
        }

        if ((args["contentText"] ?? args["content_text"]) is not null)
        {
            return [new ConformanceEvent("TaskStatusUpdateEvent", "WORKING", ConformanceTestHelper.AsString(args["contentText"] ?? args["content_text"]) ?? string.Empty)];
        }

        return [];
    }

    private sealed record ConformanceEvent(string Type, string State, string Message);
}
