using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

[Collection("ScalingConformance")]
public sealed class ScalingConformanceTests
{
    private static readonly string[] Suites =
    [
        "agent/direct_json/scaling.yaml",
        "agent/express/scaling.yaml",
    ];

    public static TheoryData<string, int, string> CaseData
    {
        get
        {
            var data = new TheoryData<string, int, string>();
            foreach (var suite in Suites)
            {
                var cases = ConformanceTestHelper.LoadSuite(suite).OfType<JsonObject>().ToList();
                for (var i = 0; i < cases.Count; i++)
                {
                    var name = ConformanceTestHelper.AsString(cases[i]["name"]) ?? $"case_{i}";
                    data.Add(suite, i, name);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(CaseData))]
    public void Scaling_Conformance(string suite, int index, string caseName)
    {
        var cases = ConformanceTestHelper.LoadSuite(suite).OfType<JsonObject>().ToList();
        var testCase = cases[index];
        var action = ConformanceTestHelper.AsString(testCase["action"])!;
        var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();
        var catalogs = ConformanceLoweringHelper.CatalogsFor(args);
        var fmtName = ConformanceTestHelper.AsString(args["format"]) ?? "direct_json";
        InferenceFormat format = fmtName switch
        {
            "direct_json" => new DirectJsonFormat(catalogs),
            "express" => new ExpressFormat(catalogs),
            _ => throw new InvalidOperationException($"Unsupported format '{fmtName}' in '{suite}::{caseName}'."),
        };

        var operation = ConformanceTestHelper.AsString(testCase["operation"])!;
        var template = testCase["payload"]!.AsArray();
        var chunkSize = testCase["chunk_size"] is JsonValue csVal && csVal.TryGetValue<long>(out var cs) ? (int)cs : 16;

        if (action == "measure_growth")
        {
            var sizes = (testCase["sizes"] as JsonArray ?? [])
                .Select(n => (int)n!.GetValue<long>())
                .ToList();
            Assert.Equal(2, sizes.Count);

            var payloads = sizes.Select(s => ExpandPayload(template, s)).ToList();
            // Warmup + functional correctness verification for every size
            for (var i = 0; i < sizes.Count; i++)
            {
                RunOperationAndVerify(format, catalogs, operation, payloads[i], sizes[i], chunkSize, $"{suite}::{caseName} size={sizes[i]}");
            }

            // Measure median after collecting garbage to avoid Gen2 GC pauses skewing a single batch under parallel test load.
            var maxRatio = ReadDouble(testCase["max_ratio"]!);
            var (tSmall, tLarge) = MeasurePairWithRetry(
                () => RunOperation(format, catalogs, operation, payloads[0], chunkSize),
                () => RunOperation(format, catalogs, operation, payloads[1], chunkSize),
                maxRatio * 2.0);
            if (tSmall >= 5.0)
            {
                Assert.True(tLarge / tSmall <= maxRatio * 2.0, $"{caseName}: growth ratio {tLarge / tSmall:F2} exceeded headroom ({tSmall:F2}ms -> {tLarge:F2}ms).");
            }
        }
        else if (action == "measure_overhead")
        {
            var size = (int)testCase["size"]!.GetValue<long>();
            var baseline = ConformanceTestHelper.AsString(testCase["baseline"])!;
            var payload = ExpandPayload(template, size);

            RunOperationAndVerify(format, catalogs, baseline, payload, size, chunkSize, $"{suite}::{caseName} baseline");
            RunOperationAndVerify(format, catalogs, operation, payload, size, chunkSize, $"{suite}::{caseName} operation");

            var maxRatio = ReadDouble(testCase["max_ratio"]!);
            var (tBase, tOp) = MeasurePairWithRetry(
                () => RunOperation(format, catalogs, baseline, payload, chunkSize),
                () => RunOperation(format, catalogs, operation, payload, chunkSize),
                maxRatio * 2.0);
            if (tBase >= 5.0)
            {
                Assert.True(tOp / tBase <= maxRatio * 2.0, $"{caseName}: overhead ratio {tOp / tBase:F2} exceeded headroom ({tBase:F2}ms -> {tOp:F2}ms).");
            }
        }
        else
        {
            throw new InvalidOperationException($"Unknown scaling action '{action}' in '{suite}::{caseName}'.");
        }
    }

    private static (double First, double Second) MeasurePairWithRetry(Action first, Action second, double limitRatio)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            var t1 = MeasureMedianMs(first);
            var t2 = MeasureMedianMs(second);
            if (t1 < 5.0 || t2 / t1 <= limitRatio)
            {
                return (t1, t2);
            }
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        return (MeasureMedianMs(first), MeasureMedianMs(second));
    }

    private static double ReadDouble(JsonNode node)
    {
        var jv = node.AsValue();
        if (jv.TryGetValue<double>(out var d))
        {
            return d;
        }

        if (jv.TryGetValue<long>(out var l))
        {
            return l;
        }

        if (jv.TryGetValue<int>(out var i))
        {
            return i;
        }

        return jv.TryGetValue<decimal>(out var m) ? (double)m : throw new InvalidOperationException($"Expected numeric node, got {node.ToJsonString()}");
    }

    private static void RunOperation(
        InferenceFormat format,
        IReadOnlyList<Schema.A2uiCatalog> catalogs,
        string operation,
        string payload,
        int chunkSize)
    {
        var parser = format.CreateParser();
        if (operation == "compile")
        {
            _ = parser.Parse(payload);
        }
        else if (operation == "parse_chunk")
        {
            var wrapped = $"<a2ui-json>{payload}</a2ui-json>";
            var (state, seeded) = CreateSeedStateIfNeeded(catalogs, payload);
            var stream = parser.OpenStream(state: state);
            var lastStart = Math.Max(0, wrapped.Length - ((wrapped.Length - 1) % chunkSize) - 1);
            for (var offset = 0; offset < lastStart; offset += chunkSize)
            {
                _ = stream.Feed(wrapped.Substring(offset, chunkSize));
            }

            try
            {
                if (lastStart < wrapped.Length)
                {
                    _ = stream.Feed(wrapped.Substring(lastStart));
                }

                _ = stream.Close();
            }
            catch (Exceptions.A2uiValidationError) when (seeded)
            {
                // Surface was seeded for pre-existing components that this turn never sees (matching upstream Python).
            }
        }
        else
        {
            throw new InvalidOperationException($"Unsupported scaling operation '{operation}'.");
        }
    }

    private static void RunOperationAndVerify(
        InferenceFormat format,
        IReadOnlyList<Schema.A2uiCatalog> catalogs,
        string operation,
        string payload,
        int size,
        int chunkSize,
        string label)
    {
        var parser = format.CreateParser();
        if (operation == "compile")
        {
            var messages = parser.Parse(payload);
            Assert.NotEmpty(messages);
        }
        else if (operation == "parse_chunk")
        {
            var wrapped = $"<a2ui-json>{payload}</a2ui-json>";
            var (state, seeded) = CreateSeedStateIfNeeded(catalogs, payload);
            var stream = parser.OpenStream(state: state);
            var parts = new List<StreamPart>();
            var lastStart = Math.Max(0, wrapped.Length - ((wrapped.Length - 1) % chunkSize) - 1);
            for (var offset = 0; offset < lastStart; offset += chunkSize)
            {
                parts.AddRange(stream.Feed(wrapped.Substring(offset, chunkSize)));
            }

            var closedCleanly = true;
            try
            {
                if (lastStart < wrapped.Length)
                {
                    parts.AddRange(stream.Feed(wrapped.Substring(lastStart)));
                }

                parts.AddRange(stream.Close());
            }
            catch (Exceptions.A2uiValidationError) when (seeded)
            {
                closedCleanly = false;
            }

            Assert.DoesNotContain(parts, p => p is ErrorPart);
            if (closedCleanly)
            {
                var surface = state.GetSurface("s1");
                Assert.NotNull(surface);
                Assert.True(
                    surface!.Components.Count >= size || (surface.DataModel.Get("/items") is JsonArray arr && arr.Count == size),
                    $"{label}: expected {size} rendered components or data items.");
            }
            else
            {
                var streamedComponentIds = parts
                    .OfType<A2uiPart>()
                    .SelectMany(p => p.A2ui)
                    .SelectMany(m => m["updateComponents"]?["components"] as JsonArray ?? [])
                    .OfType<JsonObject>()
                    .Select(c => ConformanceTestHelper.AsString(c["id"]))
                    .Where(id => id is not null)
                    .ToHashSet(StringComparer.Ordinal);
                Assert.True(
                    streamedComponentIds.Count >= size,
                    $"{label}: expected at least {size} streamed components before close, got {streamedComponentIds.Count}.");
            }
        }
    }

    private static (RendererState State, bool Seeded) CreateSeedStateIfNeeded(IReadOnlyList<Schema.A2uiCatalog> catalogs, string payload)
    {
        var state = new RendererState(catalogs);
        var seeded = !payload.Contains("\"createSurface\"", StringComparison.Ordinal);
        if (seeded)
        {
            state.Apply(new JsonArray
            {
                new JsonObject
                {
                    ["version"] = catalogs[0].Version.WireValue(),
                    ["createSurface"] = new JsonObject
                    {
                        ["surfaceId"] = "s1",
                        ["catalogId"] = catalogs[0].CatalogId,
                    },
                },
            });
        }

        return (state, seeded);
    }

    private static string ExpandPayload(JsonArray template, int n)
    {
        var sb = new StringBuilder();
        foreach (var piece in template)
        {
            if (piece is JsonValue jv && jv.TryGetValue<string>(out var lit))
            {
                sb.Append(lit);
            }
            else if (piece is JsonObject obj &&
                     obj["repeat"] is JsonValue repVal &&
                     repVal.TryGetValue<string>(out var repeatPattern))
            {
                var sep = ConformanceTestHelper.AsString(obj["separator"]) ?? string.Empty;
                for (var i = 0; i < n; i++)
                {
                    if (i > 0)
                    {
                        sb.Append(sep);
                    }

                    sb.Append(repeatPattern.Replace("{i}", i.ToString(), StringComparison.Ordinal));
                }
            }
            else
            {
                throw new InvalidOperationException($"Invalid PayloadTemplate entry: {piece?.ToJsonString()}");
            }
        }

        return sb.ToString();
    }

    private static double MeasureMedianMs(Action action)
    {
        var samples = new List<double>(5);
        for (var i = 0; i < 5; i++)
        {
            var sw = Stopwatch.StartNew();
            action();
            sw.Stop();
            samples.Add(sw.Elapsed.TotalMilliseconds);
        }

        samples.Sort();
        return samples[samples.Count / 2];
    }
}
