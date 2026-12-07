using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

public sealed class RendererStateConformanceTests
{
    private const string Suite = "agent/renderer_state.yaml";

    private static readonly Lazy<IReadOnlyList<JsonObject>> Cases = new(() =>
        ConformanceTestHelper.LoadSuite(Suite).OfType<JsonObject>().ToList());

    public static TheoryData<int, string, string> CaseData
    {
        get
        {
            var data = new TheoryData<int, string, string>();
            var cases = Cases.Value;
            for (var i = 0; i < cases.Count; i++)
            {
                var testCase = cases[i];
                var name = ConformanceTestHelper.AsString(testCase["name"]) ?? $"case_{i}";
                foreach (var version in ConformanceLoweringHelper.SuiteVersions)
                {
                    if (version == "v0.9-lowered" && ConformanceLoweringHelper.V09SkipReason(Suite, testCase) is not null)
                    {
                        continue;
                    }

                    data.Add(i, name, version);
                }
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
    public void RendererState_Conformance(int index, string caseName, string version)
    {
        var originalCase = Cases.Value[index];
        Assert.Equal("renderer_state_turns", ConformanceTestHelper.AsString(originalCase["action"]));

        var isLowered = version == "v0.9-lowered";
        JsonNode[] rawCatalogs = originalCase["catalogs"] is JsonArray ca
            ? ca.Select(n => n!.DeepClone()!).ToArray()
            : [JsonValue.Create(ConformanceLoweringHelper.DefaultCatalog)!];

        string? injectedCatalogId = null;
        if (isLowered)
        {
            injectedCatalogId = ConformanceLoweringHelper.InjectedCatalogId(
                originalCase,
                ConformanceLoweringHelper.DefaultCatalog);
            rawCatalogs = rawCatalogs.Select(c => ConformanceLoweringHelper.LowerCatalogEntry(c)!).ToArray();
        }

        var catalogs = rawCatalogs.Select(ConformanceLoweringHelper.SetupCatalogFromDocument).ToList();
        var state = new RendererState(catalogs);

        var turns = (originalCase["turns"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        for (var turnIndex = 0; turnIndex < turns.Count; turnIndex++)
        {
            var turn = turns[turnIndex];
            var label = $"{caseName} [{version}] turn {turnIndex}";
            var expectErr = ConformanceTestHelper.GetProp(turn, "expect_error");

            Action applyTurn;
            if (turn.ContainsKey("payload"))
            {
                var rawPayload = turn["payload"]!.DeepClone()!;
                var messages = isLowered
                    ? ConformanceLoweringHelper.LowerMessages(rawPayload.AsArray(), defaultCatalogId: injectedCatalogId)
                    : rawPayload;

                applyTurn = () => state.Apply(messages);
            }
            else
            {
                var formatName = ConformanceTestHelper.AsString(turn["format"]) ?? "direct_json";
                var isExpress = formatName == "express";
                InferenceFormat format = formatName switch
                {
                    "express" => new ExpressFormat(catalogs),
                    "direct_json" => new DirectJsonFormat(catalogs),
                    _ => throw new InvalidOperationException($"Unsupported format '{formatName}' in {label}."),
                };

                var parser = format.CreateParser();
                var rawResponse = ConformanceTestHelper.AsString(turn["response"]) ?? string.Empty;
                var catId = rawResponse.Contains("\"catalogId\"", StringComparison.Ordinal) ? null : injectedCatalogId;
                var turnInput = isLowered && !isExpress
                    ? ConformanceLoweringHelper.LowerText(rawResponse, catId)
                    : rawResponse;

                applyTurn = () => parser.ParseResponse(turnInput, state: state);
            }

            if (expectErr is not null)
            {
                ConformanceLoweringHelper.AssertErrorMatches(expectErr, applyTurn, label);
                continue;
            }

            applyTurn();

            if (turn["expect_surfaces"] is JsonObject expectSurfaces)
            {
                AssertExpectedSurfaces(state, expectSurfaces, isLowered, label);
            }
        }
    }

    private static void AssertExpectedSurfaces(
        RendererState state,
        JsonObject expectSurfaces,
        bool isLowered,
        string label)
    {
        Assert.Equal(
            expectSurfaces.Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray(),
            state.SurfaceIds.OrderBy(k => k, StringComparer.Ordinal).ToArray());

        foreach (var kv in expectSurfaces)
        {
            var surfaceId = kv.Key;
            var expectedSurface = ConformanceTestHelper.AsObject(kv.Value)!;
            var surface = state.GetSurface(surfaceId);
            Assert.NotNull(surface);

            if (expectedSurface["components"] is JsonObject expectedComps)
            {
                Assert.Equal(
                    expectedComps.Select(c => c.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray(),
                    surface!.Components.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());

                foreach (var compKv in expectedComps)
                {
                    var comp = surface.Components.GetValueOrDefault(compKv.Key);
                    Assert.NotNull(comp);

                    var rawProps = new JsonObject();
                    foreach (var p in comp!.Properties)
                    {
                        rawProps[p.Key] = p.Value?.DeepClone();
                    }

                    var liftedProps = isLowered
                        ? ConformanceLoweringHelper.LiftValueKeys(rawProps) as JsonObject ?? new JsonObject()
                        : rawProps;

                    var actualComp = new JsonObject { ["component"] = comp.Type };
                    foreach (var p in liftedProps)
                    {
                        actualComp[p.Key] = p.Value?.DeepClone();
                    }

                    Assert.True(
                        JsonNode.DeepEquals(compKv.Value, actualComp),
                        $"{label} surface '{surfaceId}' component '{compKv.Key}' mismatch.\nExpected: {compKv.Value?.ToJsonString()}\nActual:   {actualComp.ToJsonString()}");
                }
            }

            if (expectedSurface.TryGetPropertyValue("data", out var expectedData))
            {
                var actualData = surface!.DataModel.Get("/")?.DeepClone() ?? new JsonObject();
                Assert.True(
                    JsonNode.DeepEquals(expectedData, actualData),
                    $"{label} surface '{surfaceId}' data mismatch.\nExpected: {expectedData?.ToJsonString()}\nActual:   {actualData.ToJsonString()}");
            }
        }
    }
}
