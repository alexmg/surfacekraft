using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.A2a;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Parser;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

public sealed class A2aIntegrationConformanceTests
{
    [Fact]
    public void A2aSuite_SupportedActionsConformance()
    {
        var cases = ConformanceTestHelper.LoadSuite("a2a_integration.yaml");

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
                    case "create_a2ui_part":
                    {
                        var data = args["data"] ?? new JsonObject();
                        var versionString = ConformanceTestHelper.AsString(args["version"]);
                        var version = versionString is null ? null : (A2uiVersion?)ParseVersion(versionString);
                        var expectedMime = ConformanceTestHelper.AsString(testCase["expect"]?["mimeType"] ?? testCase["expect"]?["mime_type"])!;
                        var part = A2uiA2a.CreateA2uiPart(data, version);
                        Assert.True(part.Metadata.TryGetValue(A2uiA2a.MimeTypeKey, out var mimeObj));
                        Assert.Equal(expectedMime, mimeObj as string);
                        break;
                    }
                    case "is_a2ui_part":
                    {
                        var mimeType = ConformanceTestHelper.AsString(args["mimeType"] ?? args["mime_type"])!;
                        var part = new A2uiDataPart(new JsonObject(), new Dictionary<string, object>
                        {
                            [A2uiA2a.MimeTypeKey] = mimeType,
                        });

                        var expected = ConformanceTestHelper.AsBool(testCase["expect"]);
                        Assert.Equal(expected, A2uiA2a.IsA2uiPart(part));
                        break;
                    }
                    case "get_extension":
                    {
                        var version = ParseVersion(ConformanceTestHelper.AsString(args["version"]) ?? "0.8");
                        var acceptsInlineNode = args["acceptsInlineCatalogs"] ?? args["accepts_inline_catalogs"];
                        var acceptsInline = acceptsInlineNode is not null && ConformanceTestHelper.AsBool(acceptsInlineNode);
                        var supportedCatalogIds = ((args["supportedCatalogIds"] ?? args["supported_catalog_ids"]) as JsonArray)?.Select(n => n!.GetValue<string>()).ToList();
                        var extension = A2uiA2a.GetA2uiAgentExtension(version, acceptsInline, supportedCatalogIds);

                        var expected = ConformanceTestHelper.AsObject(testCase["expect"])!;
                        Assert.Equal(ConformanceTestHelper.AsString(expected["uri"]), extension.Uri);
                        var expectedParams = ConformanceTestHelper.AsObject(expected["params"]);
                        if (expectedParams is null)
                        {
                            Assert.Null(extension.Params);
                        }
                        else
                        {
                            Assert.NotNull(extension.Params);
                            foreach (var kv in expectedParams)
                            {
                                Assert.True(extension.Params!.ContainsKey(kv.Key));
                            }
                        }

                        break;
                    }
                    case "try_activate_extension":
                    {
                        var uris = (args["uris"] as JsonArray)?.Select(n => n!.GetValue<string>()).ToList() ?? [];
                        var expected = ConformanceTestHelper.AsBool(testCase["expect"]);
                        Assert.Equal(expected, A2uiA2a.TryActivateExtension(uris));
                        break;
                    }
                    case "try_activate":
                    {
                        var requested = (args["requested"] as JsonArray)?.Select(n => n!.GetValue<string>()).ToList() ?? [];
                        var advertised = (args["advertised"] as JsonArray)?.Select(n => n!.GetValue<string>()).ToList() ?? [];
                        var expected = ConformanceTestHelper.AsObject(testCase["expect"])!;

                        var result = A2uiA2a.TryActivateVersion(requested, advertised);
                        Assert.Equal(ConformanceTestHelper.AsString(expected["activated"]), result.Activated);

                        var expectedVersion = ConformanceTestHelper.AsString(expected["version"]);
                        if (expectedVersion is null)
                        {
                            Assert.Null(result.Version);
                        }
                        else
                        {
                            Assert.Equal(expectedVersion, result.Version);
                        }

                        break;
                    }
                    case "select_newest":
                    {
                        var requested = (args["requested"] as JsonArray)?.Select(n => n!.GetValue<string>()).ToList() ?? [];
                        var advertised = (args["advertised"] as JsonArray)?.Select(n => n!.GetValue<string>()).ToList() ?? [];
                        var expected = ConformanceTestHelper.AsString(testCase["expect"]?["newest"]);
                        var actual = A2uiA2a.SelectNewest(requested, advertised);
                        Assert.Equal(expected, actual);
                        break;
                    }
                    case "handle_rpc":
                    {
                        var runnerOutput = ConformanceTestHelper.AsString(args["runner_output"]) ?? string.Empty;
                        var actualParts = ConvertRunnerOutputToRpcParts(runnerOutput);
                        var expectedParts = ConformanceTestHelper.AsArray(testCase["expect"]?["parts"]) ?? new JsonArray();

                        Assert.Equal(expectedParts.Count, actualParts.Count);
                        for (var i = 0; i < expectedParts.Count; i++)
                        {
                            var expectedPart = ConformanceTestHelper.AsObject(expectedParts[i])!;
                            var actual = actualParts[i];
                            Assert.Equal(ConformanceTestHelper.AsString(expectedPart["kind"]), actual.Kind);

                            if (expectedPart["text"] is not null)
                            {
                                Assert.Equal(ConformanceTestHelper.AsString(expectedPart["text"]), actual.Text);
                            }

                            if (expectedPart["mimeType"] is not null)
                            {
                                Assert.Equal(ConformanceTestHelper.AsString(expectedPart["mimeType"]), actual.MimeType);
                            }

                            if (expectedPart["data"] is not null)
                            {
                                Assert.NotNull(actual.Data);
                                Assert.True(JsonNode.DeepEquals(expectedPart["data"], actual.Data));
                            }
                        }

                        break;
                    }
                    default:
                        throw new InvalidOperationException($"Unsupported A2A conformance action: {action}");
                }
            }
            catch (Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"A2A conformance case '{name}' failed: {ex.Message}");
            }
        }
    }

    private static A2uiVersion ParseVersion(string value) =>
        value switch
        {
            "0.8" or "v0.8" => A2uiVersion.V08,
            "0.9" or "v0.9" => A2uiVersion.V09,
            "0.9.1" or "v0.9.1" => A2uiVersion.V091,
            "1.0" or "v1.0" => A2uiVersion.V10,
            _ => throw new InvalidOperationException($"Unsupported A2UI version '{value}'."),
        };

    private static IReadOnlyList<ConformancePart> ConvertRunnerOutputToRpcParts(string runnerOutput)
    {
        if (!Surfacekraft.A2ui.AgentSdk.Parser.A2uiResponseParser.HasA2uiParts(runnerOutput))
        {
            return [ConformancePart.TextPart(runnerOutput)];
        }

        IReadOnlyList<ResponsePart> parsed;
        try
        {
            parsed = Surfacekraft.A2ui.AgentSdk.Parser.A2uiResponseParser.ParseResponseToParts(runnerOutput);
        }
        catch
        {
            return [ConformancePart.TextPart(runnerOutput)];
        }

        var output = new List<ConformancePart>();
        foreach (var part in parsed)
        {
            if (!string.IsNullOrEmpty(part.Text))
            {
                output.Add(ConformancePart.TextPart(part.Text));
            }

            if (part.A2uiJson is { Count: > 0 } a2uiJson)
            {
                foreach (var message in a2uiJson.OfType<JsonObject>())
                {
                    output.Add(ConformancePart.DataPart(message, A2uiA2a.A2uiMimeType));
                }
            }
        }

        return output;
    }

    private sealed record ConformancePart(string Kind, string? Text, string? MimeType, JsonNode? Data)
    {
        public static ConformancePart TextPart(string text) => new("text", text, null, null);

        public static ConformancePart DataPart(JsonNode data, string mimeType) =>
            new("data", null, mimeType, data.DeepClone());
    }
}
