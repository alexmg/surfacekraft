using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;
using BasicCatalogProvider = Surfacekraft.A2ui.AgentSdk.BasicCatalog.BasicCatalog;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

public sealed class BasicExamplesValidationTests
{
    private sealed record ExampleSet(A2uiVersion Version, string DirectoryName, int ExpectedFileCount);

    private static readonly ExampleSet[] ExampleSets =
    [
        new(A2uiVersion.V09, "v0_9", 44),
        new(A2uiVersion.V091, "v0_9_1", 43),
        new(A2uiVersion.V10, "v1", 43),
    ];

    private static readonly Lazy<IReadOnlyDictionary<A2uiVersion, A2uiCatalog>> Catalogs = new(() =>
        ExampleSets.ToDictionary(set => set.Version, set => BasicCatalogProvider.GetCatalog(set.Version)));

    private static readonly Lazy<IReadOnlyDictionary<A2uiVersion, IReadOnlyList<string>>> ExampleFiles = new(() =>
        ExampleSets.ToDictionary(
            set => set.Version,
            set => (IReadOnlyList<string>)Directory.GetFiles(
                    Path.Combine(ConformanceTestHelper.SubmoduleRoot, "catalogs", "basic", set.DirectoryName, "examples"),
                    "*.json",
                    SearchOption.TopDirectoryOnly)
                .OrderBy(p => p, StringComparer.Ordinal)
                .ToList()));

    public static TheoryData<A2uiVersion, string> ExampleFileNames
    {
        get
        {
            var data = new TheoryData<A2uiVersion, string>();
            foreach (var set in ExampleSets)
            {
                foreach (var file in ExampleFiles.Value[set.Version])
                {
                    data.Add(set.Version, Path.GetFileName(file));
                }
            }

            return data;
        }
    }

    [Theory]
    [InlineData(A2uiVersion.V09)]
    [InlineData(A2uiVersion.V091)]
    [InlineData(A2uiVersion.V10)]
    public void Discovers_All_Bundled_Basic_Examples(A2uiVersion version)
    {
        var set = ExampleSets.Single(s => s.Version == version);
        Assert.Equal(set.ExpectedFileCount, ExampleFiles.Value[version].Count);
    }

    [Theory]
    [MemberData(nameof(ExampleFileNames))]
    public void Bundled_Basic_Example_Validates_And_RoundTrips(A2uiVersion version, string fileName)
    {
        var catalog = Catalogs.Value[version];
        var set = ExampleSets.Single(s => s.Version == version);
        var fullPath = Path.Combine(
            ConformanceTestHelper.SubmoduleRoot, "catalogs", "basic", set.DirectoryName, "examples", fileName);
        var doc = JsonNode.Parse(File.ReadAllText(fullPath));
        var messages = doc switch
        {
            JsonArray arr => arr,
            JsonObject obj when obj["messages"] is JsonArray msgs => msgs,
            _ => throw new InvalidOperationException($"Unexpected JSON structure in example '{fileName}'."),
        };

        if (doc is JsonObject docObj && docObj["customComponents"] is JsonArray customArray)
        {
            var customNames = customArray.Select(n => n?.GetValue<string>()).Where(s => !string.IsNullOrEmpty(s)).ToList();
            if (customNames.Count > 0)
            {
                catalog = AugmentCatalogWithCustomComponents(catalog, customNames!);
            }
        }

        Assert.NotEmpty(messages);

        // 1. Validate stateful application with RendererState (strict mode)
        var messageObjects = messages.OfType<JsonObject>().ToList();
        var splitTurns = string.Equals(fileName, "incremental-dashboard.json", StringComparison.Ordinal);
        var turns = splitTurns ? SplitIntoTurns(messageObjects) : [messageObjects];
        var config = splitTurns ? new ValidationConfig(allowOrphanComponents: true) : ValidationConfig.Strict;
        var state = new RendererState([catalog]);
        foreach (var turn in turns)
        {
            state.Apply(new JsonArray(turn.Select(m => m.DeepClone()).ToArray()), config);
        }

        Assert.NotEmpty(state.SurfaceIds);

        // 2. Round-trip through Express format (decompile -> parseResponse) & verify resulting state
        var expressFormat = new ExpressFormat([catalog]);
        var expressParser = expressFormat.CreateParser();
        var expressState = new RendererState([catalog]);
        foreach (var turn in turns)
        {
            var turnExpress = expressFormat.Decompile(turn);
            var turnReparsed = expressParser
                .ParseResponse(turnExpress, wrapped: false, state: expressState)
                .SelectMany(p => p.A2ui)
                .ToList();
            Assert.NotEmpty(turnReparsed);
        }

        Assert.Equal(
            state.SurfaceIds.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            expressState.SurfaceIds.OrderBy(x => x, StringComparer.Ordinal).ToArray());

        // 3. Round-trip through DirectJson format
        var directJsonFormat = new DirectJsonFormat([catalog]);
        var directParser = directJsonFormat.CreateParser();
        var directState = new RendererState([catalog]);
        foreach (var turn in turns)
        {
            var turnDirect = directJsonFormat.Decompile(turn);
            var turnReparsed = directParser
                .ParseResponse(turnDirect, wrapped: true, state: directState)
                .SelectMany(p => p.A2ui)
                .ToList();
            Assert.NotEmpty(turnReparsed);
        }

        Assert.Equal(
            state.SurfaceIds.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            directState.SurfaceIds.OrderBy(x => x, StringComparer.Ordinal).ToArray());
    }

    private static List<List<JsonObject>> SplitIntoTurns(List<JsonObject> messageObjects)
    {
        var turns = new List<List<JsonObject>>();
        var current = new List<JsonObject>();
        var seenUpdateComponents = false;
        foreach (var msg in messageObjects)
        {
            if (msg.ContainsKey("updateComponents") && seenUpdateComponents && current.Count > 0)
            {
                turns.Add(current);
                current = [];
            }

            if (msg.ContainsKey("updateComponents"))
            {
                seenUpdateComponents = true;
            }

            current.Add(msg);
        }

        if (current.Count > 0)
        {
            turns.Add(current);
        }

        return turns;
    }

    private static A2uiCatalog AugmentCatalogWithCustomComponents(A2uiCatalog baseCatalog, IReadOnlyList<string> customComponentNames)
    {
        var doc = baseCatalog.ToJson();
        var components = doc["components"]!.AsObject();
        var anyCompOneOf = doc["$defs"]?["anyComponent"]?["oneOf"]?.AsArray();
        var commonTypesRef = baseCatalog.Version == A2uiVersion.V10
            ? "https://a2ui.org/specification/v1_0/common_types.json"
            : "https://a2ui.org/specification/v0_9/common_types.json";

        var sampleComp = components.First().Value?.AsObject();
        var allOf = sampleComp?["allOf"]?.AsArray();
        var commonRefs = allOf?
            .Where(node => node is JsonObject obj && obj.ContainsKey("$ref"))
            .Select(n => n!.DeepClone())
            .ToList() ?? [];

        foreach (var name in customComponentNames)
        {
            if (components.ContainsKey(name))
            {
                continue;
            }

            anyCompOneOf?.Add(new JsonObject { ["$ref"] = $"#/components/{name}" });

            var compAllOf = new JsonArray(commonRefs.Select(r => r.DeepClone()).ToArray());
            compAllOf.Add(new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["component"] = new JsonObject { ["const"] = name },
                    ["children"] = new JsonObject { ["$ref"] = $"{commonTypesRef}#/$defs/ChildList" },
                    ["child"] = new JsonObject { ["$ref"] = $"{commonTypesRef}#/$defs/Child" },
                },
                ["required"] = new JsonArray { "component" },
            });

            components[name] = new JsonObject
            {
                ["type"] = "object",
                ["allOf"] = compAllOf,
            };
        }

        return A2uiCatalog.FromJson(doc, protocolVersion: baseCatalog.ProtocolVersion, catalogId: baseCatalog.CatalogId);
    }
}
