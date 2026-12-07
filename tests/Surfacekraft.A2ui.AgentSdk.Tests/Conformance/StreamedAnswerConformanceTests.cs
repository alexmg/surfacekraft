using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

public sealed class StreamedAnswerConformanceTests
{
    private const string Suite = "agent/streamed_answer.yaml";

    private static readonly Lazy<IReadOnlyList<JsonObject>> Cases = new(() =>
        ConformanceTestHelper.LoadSuite(Suite).OfType<JsonObject>().ToList());

    public static TheoryData<int, string> CaseData
    {
        get
        {
            var data = new TheoryData<int, string>();
            var cases = Cases.Value;
            for (var i = 0; i < cases.Count; i++)
            {
                var name = ConformanceTestHelper.AsString(cases[i]["name"]) ?? $"case_{i}";
                data.Add(i, name);
            }

            return data;
        }
    }

    [Fact]
    public void Suite_Is_Not_Empty()
    {
        Assert.NotEmpty(Cases.Value);
    }

    [Theory]
    [MemberData(nameof(CaseData))]
    public void StreamedAnswer_Conformance(int index, string caseName)
    {
        var testCase = Cases.Value[index];
        Assert.Equal("stream_answer", ConformanceTestHelper.AsString(testCase["action"]));

        var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();
        var catalogs = ConformanceLoweringHelper.CatalogsFor(args);
        var fmtName = ConformanceTestHelper.AsString(args["format"]) ?? "direct_json";
        InferenceFormat format = fmtName switch
        {
            "direct_json" => new DirectJsonFormat(catalogs),
            "express" => new ExpressFormat(catalogs),
            _ => throw new InvalidOperationException($"Unsupported format '{fmtName}' in '{caseName}'."),
        };

        var processor = new A2uiRequestProcessor(catalogs, format);
        var rendererCatalogs = args["renderer_catalogs"] is JsonArray rcArr
            ? rcArr.Select(ConformanceLoweringHelper.SetupCatalogFromDocument).ToList()
            : catalogs;
        var rendererState = new RendererState(rendererCatalogs);

        if (testCase.TryGetPropertyValue("expect_error", out var expectError) && expectError is not null)
        {
            ConformanceLoweringHelper.AssertErrorMatches(
                expectError,
                () => new StreamedAnswer(processor, rendererState),
                caseName);
            return;
        }

        var answer = new StreamedAnswer(processor, rendererState);
        var steps = (testCase["steps"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            var label = $"{caseName} step {i}";
            var input = ConformanceTestHelper.AsString(step["input"]) ?? string.Empty;
            answer.Feed(input);

            if (step["expect_parts"] is JsonArray expectedParts)
            {
                AssertPartsMatch(answer.Parts, rendererState, expectedParts, label);
            }

            if (step.ContainsKey("expect_in_block"))
            {
                Assert.Equal(ConformanceTestHelper.AsBool(step["expect_in_block"]), answer.IsInBlock);
            }
        }

        answer.Close();

        if (testCase["expect_close"] is JsonArray expectedClose)
        {
            AssertPartsMatch(answer.Parts, rendererState, expectedClose, $"{caseName} close");
        }
    }

    private static void AssertPartsMatch(
        IReadOnlyList<AnswerPart> actualParts,
        RendererState rendererState,
        JsonArray expectedParts,
        string label)
    {
        var actualSerialized = new JsonArray();
        foreach (var part in actualParts)
        {
            switch (part)
            {
                case AnswerTextPart tp:
                    actualSerialized.Add(new JsonObject { ["text"] = tp.Text });
                    break;
                case AnswerSurfacePart sp:
                    Assert.Same(rendererState.GetSurface(sp.Surface.Id), sp.Surface);
                    actualSerialized.Add(new JsonObject { ["surface"] = sp.Surface.Id });
                    break;
                case AnswerErrorPart ep:
                    actualSerialized.Add(new JsonObject
                    {
                        ["error"] = new JsonObject
                        {
                            ["category"] = ConformanceLoweringHelper.CategoryOf(ep.Error),
                        },
                    });
                    break;
                default:
                    throw new InvalidOperationException($"Unexpected AnswerPart: {part.GetType().Name}");
            }
        }

        Assert.True(
            JsonNode.DeepEquals(expectedParts, actualSerialized),
            $"{label}: answer parts mismatch.\nExpected: {expectedParts.ToJsonString()}\nActual:   {actualSerialized.ToJsonString()}");
    }
}
