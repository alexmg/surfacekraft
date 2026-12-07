using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

public sealed class E2eScenariosConformanceTests
{
    private static readonly Lazy<IReadOnlyList<(string SuitePath, JsonObject Scenario)>> Scenarios = new(() =>
    {
        var e2eRoot = Path.Combine(ConformanceTestHelper.ConformanceDir, "e2e");
        var files = Directory.GetFiles(e2eRoot, "*.yaml", SearchOption.AllDirectories)
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();

        var result = new List<(string, JsonObject)>();
        foreach (var file in files)
        {
            var relSuite = Path.GetRelativePath(ConformanceTestHelper.ConformanceDir, file).Replace('\\', '/');
            var arr = ConformanceTestHelper.LoadYamlNode(file)!.AsArray();
            foreach (var item in arr.OfType<JsonObject>())
            {
                result.Add((relSuite, item));
            }
        }

        return result;
    });

    public static TheoryData<int, string, string> ScenarioData
    {
        get
        {
            var data = new TheoryData<int, string, string>();
            var list = Scenarios.Value;
            for (var i = 0; i < list.Count; i++)
            {
                var (suitePath, scenario) = list[i];
                var name = ConformanceTestHelper.AsString(scenario["name"]) ?? $"scenario_{i}";
                data.Add(i, suitePath, name);
            }

            return data;
        }
    }

    [Fact]
    public void E2e_Scenarios_Exist()
    {
        Assert.NotEmpty(Scenarios.Value);
    }

    [Theory]
    [MemberData(nameof(ScenarioData))]
    public void E2e_Scenario_Conformance(int index, string suitePath, string scenarioName)
    {
        var (_, scenario) = Scenarios.Value[index];
        Assert.Equal("e2e_scenario", ConformanceTestHelper.AsString(scenario["action"]));

        var rawVersion = ConformanceTestHelper.AsString(scenario["protocolVersion"]) ?? "1.0";
        var catalogVersion = rawVersion == "v0.9.1" ? "v0.9" : rawVersion;
        var catalogPaths = (scenario["catalogPaths"] as JsonArray ?? [])
            .Select(p => ConformanceTestHelper.AsString(p)!)
            .ToList();
        Assert.NotEmpty(catalogPaths);

        var catalogs = catalogPaths
            .Select(p => new FileSystemCatalogProvider(
                ConformanceTestHelper.ResolveConformancePath(p),
                protocolVersion: catalogVersion).Load())
            .ToList();

        var formats = (scenario["formats"] as JsonArray ?? [])
            .Select(f => ConformanceTestHelper.AsString(f)!)
            .ToList();
        Assert.NotEmpty(formats);

        foreach (var formatName in formats)
        {
            RunFormat(scenario, suitePath, scenarioName, formatName, catalogs, rawVersion);
        }
    }

    private static void RunFormat(
        JsonObject scenario,
        string suitePath,
        string scenarioName,
        string formatName,
        List<A2uiCatalog> catalogs,
        string protocolVersion)
    {
        InferenceFormat format = formatName switch
        {
            "direct_json" => new DirectJsonFormat(catalogs),
            "express" => new ExpressFormatFactory(surfaceId: "default_surface", version: protocolVersion).CreateFormat(catalogs),
            _ => throw new InvalidOperationException($"Unsupported E2E format '{formatName}' in {suitePath}::{scenarioName}."),
        };

        var parser = format.CreateParser();
        var streamState = new RendererState(catalogs);
        var singleShotState = new RendererState(catalogs);

        var turns = (scenario["turns"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        Assert.NotEmpty(turns);

        for (var turnIdx = 0; turnIdx < turns.Count; turnIdx++)
        {
            var turn = turns[turnIdx];
            var modelChunksObj = ConformanceTestHelper.AsObject(turn["modelChunks"])!;
            var chunks = (modelChunksObj[formatName] as JsonArray ?? [])
                .Select(c => ConformanceTestHelper.AsString(c)!)
                .ToList();
            Assert.NotEmpty(chunks);

            var expectedWire = (turn["expectWire"] as JsonArray ?? []);

            // Pre-create prior-turn surfaces if updateComponents references a surface not created in this turn.
            var createdInTurn = new HashSet<string>(StringComparer.Ordinal);
            foreach (var wirePart in expectedWire.OfType<JsonObject>())
            {
                if (wirePart["a2ui"] is JsonArray a2uiList)
                {
                    foreach (var msg in a2uiList.OfType<JsonObject>())
                    {
                        if (msg["createSurface"] is JsonObject cs &&
                            ConformanceTestHelper.AsString(cs["surfaceId"]) is { } sid)
                        {
                            createdInTurn.Add(sid);
                        }
                    }
                }
            }

            foreach (var wirePart in expectedWire.OfType<JsonObject>())
            {
                if (wirePart["a2ui"] is JsonArray a2uiList)
                {
                    foreach (var msg in a2uiList.OfType<JsonObject>())
                    {
                        if (msg["updateComponents"] is JsonObject uc &&
                            ConformanceTestHelper.AsString(uc["surfaceId"]) is { } sid &&
                            !createdInTurn.Contains(sid))
                        {
                            var seedMsg = new JsonArray
                            {
                                new JsonObject
                                {
                                    ["version"] = protocolVersion == "v0.9.1" ? "v0.9" : protocolVersion,
                                    ["createSurface"] = new JsonObject
                                    {
                                        ["surfaceId"] = sid,
                                        ["catalogId"] = catalogs[0].CatalogId,
                                    },
                                },
                            };

                            if (streamState.GetSurface(sid) is null)
                            {
                                streamState.Apply(seedMsg);
                            }

                            if (singleShotState.GetSurface(sid) is null)
                            {
                                singleShotState.Apply(seedMsg);
                            }
                        }
                    }
                }
            }

            // 1. Streaming
            var stream = parser.OpenStream(state: streamState);
            var streamedParts = new List<StreamPart>();
            foreach (var chunk in chunks)
            {
                streamedParts.AddRange(stream.Feed(chunk));
            }

            streamedParts.AddRange(stream.Close());
            var actualStreamWire = ConformanceLoweringHelper.MergeTextParts(
                ConformanceLoweringHelper.PartsToJsonArray(streamedParts));

            Assert.True(
                JsonNode.DeepEquals(expectedWire, actualStreamWire),
                $"{suitePath}::{scenarioName} [{formatName}] turn {turnIdx} streaming wire mismatch.\nExpected: {expectedWire.ToJsonString()}\nActual:   {actualStreamWire.ToJsonString()}");

            // 2. Single-shot
            var singleShotParts = parser.ParseResponse(string.Concat(chunks), state: singleShotState);
            var actualSingleWire = ConformanceLoweringHelper.MergeTextParts(
                ConformanceLoweringHelper.PartsToJsonArray(singleShotParts));

            Assert.True(
                JsonNode.DeepEquals(expectedWire, actualSingleWire),
                $"{suitePath}::{scenarioName} [{formatName}] turn {turnIdx} single-shot wire mismatch.\nExpected: {expectedWire.ToJsonString()}\nActual:   {actualSingleWire.ToJsonString()}");
        }
    }
}
