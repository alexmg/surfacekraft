using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

public sealed class FormatAndProcessorConformanceTests
{
    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    private static readonly HashSet<string> SupportedProtocolVersions = new(StringComparer.Ordinal)
    {
        "0.8", "v0.8", "0.9", "v0.9", "0.9.1", "v0.9.1", "1.0", "v1.0"
    };

    private static readonly Dictionary<string, IReadOnlyList<JsonObject>> SuiteCache =
        new(StringComparer.Ordinal);

    private static IReadOnlyList<JsonObject> GetCases(string suite)
    {
        if (!SuiteCache.TryGetValue(suite, out var list))
        {
            list = ConformanceTestHelper.LoadSuite(suite).OfType<JsonObject>().ToList();
            SuiteCache[suite] = list;
        }

        return list;
    }

    private static JsonObject GetCase(string suite, int index) => GetCases(suite)[index];

    public static TheoryData<string, int, string, string> BuildCases(params string[] suites)
    {
        var data = new TheoryData<string, int, string, string>();
        foreach (var suite in suites)
        {
            var cases = GetCases(suite);
            for (var i = 0; i < cases.Count; i++)
            {
                var c = cases[i];
                var name = ConformanceTestHelper.AsString(c["name"]) ?? $"case_{i}";
                var pv = ConformanceLoweringHelper.ResolveProtocolVersion(c) ?? "v0.9";
                if (!SupportedProtocolVersions.Contains(pv))
                {
                    continue;
                }

                foreach (var version in ConformanceLoweringHelper.SuiteVersions)
                {
                    data.Add(suite, i, name, version);
                }
            }
        }

        return data;
    }

    public static TheoryData<string, int, string> BuildV1OnlyCases(params string[] suites)
    {
        var data = new TheoryData<string, int, string>();
        foreach (var suite in suites)
        {
            var cases = GetCases(suite);
            for (var i = 0; i < cases.Count; i++)
            {
                var c = cases[i];
                var name = ConformanceTestHelper.AsString(c["name"]) ?? $"case_{i}";
                var pv = ConformanceLoweringHelper.ResolveProtocolVersion(c) ?? "v0.9";
                if (!SupportedProtocolVersions.Contains(pv))
                {
                    continue;
                }

                data.Add(suite, i, name);
            }
        }

        return data;
    }

    public static TheoryData<string, int, string, string> CompilerCases =>
        BuildCases("agent/express/compiler.yaml", "agent/direct_json/compiler.yaml");

    public static TheoryData<string, int, string, string> DecompilerCases =>
        BuildCases("agent/express/decompiler.yaml", "agent/direct_json/decompiler.yaml");

    public static TheoryData<string, int, string, string> ResponseParserCases =>
        BuildCases("agent/express/response_parser.yaml", "agent/direct_json/response_parser.yaml");

    public static TheoryData<string, int, string, string> ResponseStreamingCases =>
        BuildCases("agent/direct_json/response_streaming.yaml", "agent/express/response_streaming.yaml");

    public static TheoryData<string, int, string, string> PromptGeneratorCases =>
        BuildCases("agent/direct_json/prompt_generator.yaml", "agent/express/prompt_generator.yaml");

    public static TheoryData<string, int, string> MultiCatalogCases =>
        BuildV1OnlyCases("agent/multi_catalog_formats.yaml");

    public static TheoryData<string, int, string, string> RequestProcessorCases =>
        BuildCases("agent/request_processor.yaml");

    [Theory]
    [MemberData(nameof(CompilerCases))]
    public void Compiler_Conformance(string suite, int index, string caseName, string version)
    {
        var testCase = (JsonObject)GetCase(suite, index).DeepClone();
        Assert.Equal("compile", ConformanceTestHelper.AsString(testCase["action"]));
        var args = testCase["args"] as JsonObject ?? new JsonObject();
        var isExpress = ConformanceTestHelper.AsString(args["format"]) == "express";
        string? injId = null;

        if (version == "v0.9-lowered")
        {
            if (ConformanceLoweringHelper.V09SkipReason(suite, testCase) is not null)
            {
                return;
            }

            injId = ConformanceLoweringHelper.InjectedCatalogId(testCase, ConformanceLoweringHelper.DefaultCatalog);
            testCase = ConformanceLoweringHelper.LowerCase(testCase, ConformanceLoweringHelper.DefaultCatalog);
            args = testCase["args"] as JsonObject ?? new JsonObject();
        }

        var parser = MakeParser(args);
        var payload = ConformanceTestHelper.AsString(testCase["input"]) ?? string.Empty;
        var label = $"{suite} [{version}] :: {caseName}";

        if (testCase.ContainsKey("expect_error"))
        {
            ConformanceLoweringHelper.AssertErrorMatches(testCase["expect_error"], () => CompileChecked(parser, payload), label);
            return;
        }

        var rawCompiled = CompileChecked(parser, payload);
        var compiledArr = new JsonArray(rawCompiled.Select(m => m.DeepClone()).ToArray());
        if (version == "v0.9-lowered")
        {
            compiledArr = ConformanceLoweringHelper.LiftMessages(
                compiledArr.OfType<JsonObject>(),
                join: isExpress,
                injectedCatalogId: isExpress ? null : injId);
        }

        if (testCase["expect_present"] is JsonArray expectPresent)
        {
            foreach (var pointerNode in expectPresent)
            {
                var pointer = ConformanceTestHelper.AsString(pointerNode)!;
                var val = ResolvePointer(compiledArr, pointer);
                Assert.NotNull(val);
                if (val is JsonValue jv && jv.TryGetValue<string>(out var str))
                {
                    Assert.False(string.IsNullOrEmpty(str), $"{label}: expected non-empty value at {pointer}");
                }

                DeletePointer(compiledArr, pointer);
            }
        }

        AssertJsonEqual(testCase["expect"], compiledArr, label);
    }

    [Theory]
    [MemberData(nameof(DecompilerCases))]
    public void Decompiler_Conformance(string suite, int index, string caseName, string version)
    {
        var testCase = (JsonObject)GetCase(suite, index).DeepClone();
        Assert.Equal("decompile", ConformanceTestHelper.AsString(testCase["action"]));
        var origMessages = (JsonArray)testCase["messages"]!.DeepClone();
        var args = testCase["args"] as JsonObject ?? new JsonObject();
        var isExpress = ConformanceTestHelper.AsString(args["format"]) == "express";
        string? injId = null;

        if (version == "v0.9-lowered")
        {
            if (ConformanceLoweringHelper.V09SkipReason(suite, testCase) is not null)
            {
                return;
            }

            if (!isExpress && !origMessages.OfType<JsonObject>().Any(m =>
                    m["createSurface"] is JsonObject cs && cs.ContainsKey("catalogId")))
            {
                injId = ConformanceLoweringHelper.FirstCatalogId(args, ConformanceLoweringHelper.DefaultCatalog);
            }

            testCase = ConformanceLoweringHelper.LowerCase(testCase, ConformanceLoweringHelper.DefaultCatalog);
            args = testCase["args"] as JsonObject ?? new JsonObject();
        }

        var parser = MakeParser(args);
        var messages = MessageHelpers.ToMessageModels(testCase["messages"]!.AsArray().OfType<JsonObject>());
        var label = $"{suite} [{version}] :: {caseName}";

        if (testCase.ContainsKey("expect_error"))
        {
            ConformanceLoweringHelper.AssertErrorMatches(testCase["expect_error"], () => parser.Decompile(messages), label);
            return;
        }

        var notation = parser.Decompile(messages);
        ExpectSnippet(notation, testCase["expect_contains"] as JsonArray, testCase["expect_absent"] as JsonArray, label);

        JsonArray Recompile()
        {
            var recompiled = new JsonArray(CompileChecked(parser, notation).Select(m => m.DeepClone()).ToArray());
            if (version == "v0.9-lowered")
            {
                recompiled = ConformanceLoweringHelper.LiftMessages(
                    recompiled.OfType<JsonObject>(),
                    join: isExpress,
                    injectedCatalogId: isExpress ? null : injId);
            }

            return recompiled;
        }

        if (ConformanceTestHelper.AsBool(testCase["expect_round_trip"]))
        {
            AssertJsonEqual(origMessages, Recompile(), $"{label} (round-trip)");
        }

        if (testCase.ContainsKey("expect_recompiled"))
        {
            AssertJsonEqual(testCase["expect_recompiled"], Recompile(), $"{label} (recompiled)");
        }
    }

    [Theory]
    [MemberData(nameof(ResponseParserCases))]
    public void ResponseParser_Conformance(string suite, int index, string caseName, string version)
    {
        var testCase = (JsonObject)GetCase(suite, index).DeepClone();
        var args = testCase["args"] as JsonObject ?? new JsonObject();
        var isExpress = ConformanceTestHelper.AsString(args["format"]) == "express";
        string? injId = null;

        if (version == "v0.9-lowered")
        {
            if (ConformanceLoweringHelper.V09SkipReason(suite, testCase) is not null)
            {
                return;
            }

            injId = ConformanceLoweringHelper.InjectedCatalogId(testCase, ConformanceLoweringHelper.DefaultCatalog);
            testCase = ConformanceLoweringHelper.LowerCase(testCase, ConformanceLoweringHelper.DefaultCatalog);
            args = testCase["args"] as JsonObject ?? new JsonObject();
        }

        var parser = MakeParser(args);
        var action = ConformanceTestHelper.AsString(testCase["action"]);
        var label = $"{suite} [{version}] :: {caseName}";

        switch (action)
        {
            case "unwrap":
            {
                var input = ConformanceTestHelper.AsString(testCase["input"]) ?? string.Empty;
                var expected = WithoutFinalFlags(testCase["expect"]!.AsArray());
                var actual = RawPartsToJsonArray(parser.Unwrap(input));
                AssertJsonEqual(expected, actual, label);

                var hasAny = expected.OfType<JsonObject>().Any(p => p.ContainsKey("a2ui_raw"));
                var hasComplete = expected.OfType<JsonObject>().Any(p =>
                    p.ContainsKey("a2ui_raw") && (!p.ContainsKey("is_final") || ConformanceTestHelper.AsBool(p["is_final"])));
                Assert.Equal(hasAny, parser.HasFormatContent(input));
                Assert.Equal(hasComplete, parser.HasFormatContent(input, complete: true));
                break;
            }
            case "has_format_content":
            {
                var input = ConformanceTestHelper.AsString(testCase["input"]) ?? string.Empty;
                var complete = args.ContainsKey("complete") && ConformanceTestHelper.AsBool(args["complete"]);
                var expected = ConformanceTestHelper.AsBool(testCase["expect"]);
                Assert.Equal(expected, parser.HasFormatContent(input, complete: complete));
                break;
            }
            case "wrap":
            {
                var parts = testCase["parts"]!.AsArray();
                var output = parser.Wrap(ToRawParts(parts));
                if (testCase.ContainsKey("expect_output"))
                {
                    Assert.Equal(ConformanceTestHelper.AsString(testCase["expect_output"]), output);
                }

                ExpectSnippet(output, testCase["expect_contains"] as JsonArray, null, label);
                if (ConformanceTestHelper.AsBool(testCase["expect_round_trip"]))
                {
                    var expectedRoundTrip = WithoutFinalFlags(parts);
                    var unwrapped = RawPartsToJsonArray(parser.Unwrap(output));
                    AssertJsonEqual(expectedRoundTrip, unwrapped, $"{label} (wrap round-trip)");
                }

                break;
            }
            case "parse_response":
            {
                var wrapped = !args.ContainsKey("wrapped") || ConformanceTestHelper.AsBool(args["wrapped"]);
                var input = ConformanceTestHelper.AsString(testCase["input"]) ?? string.Empty;
                if (testCase.ContainsKey("expect_error"))
                {
                    ConformanceLoweringHelper.AssertErrorMatches(
                        testCase["expect_error"],
                        () => parser.ParseResponse(input, wrapped: wrapped),
                        label);
                    return;
                }

                var parts = parser.ParseResponse(input, wrapped: wrapped);
                var actual = ConformanceLoweringHelper.PartsToJsonArray(parts);
                if (version == "v0.9-lowered")
                {
                    actual = ConformanceLoweringHelper.LiftParts(
                        actual,
                        join: isExpress,
                        injectedCatalogId: isExpress ? null : injId);
                }

                AssertJsonEqual(testCase["expect"], actual, label);
                break;
            }
            default:
                throw new InvalidOperationException($"Unknown response parser action: {action}");
        }
    }

    [Theory]
    [MemberData(nameof(ResponseStreamingCases))]
    public void ResponseStreaming_Conformance(string suite, int index, string caseName, string version)
    {
        var testCase = (JsonObject)GetCase(suite, index).DeepClone();
        Assert.Equal("parse_chunk", ConformanceTestHelper.AsString(testCase["action"]));
        var origArgs = testCase["args"] as JsonObject ?? new JsonObject();
        var isExpress = ConformanceTestHelper.AsString(origArgs["format"]) == "express";
        var declaresV1 = ConformanceLoweringHelper.CaseDeclaresV1(origArgs);
        string? injId = null;

        if (version == "v0.9-lowered")
        {
            if (ConformanceLoweringHelper.V09SkipReason(suite, testCase) is not null)
            {
                return;
            }

            injId = ConformanceLoweringHelper.InjectedCatalogId(testCase, ConformanceLoweringHelper.DefaultCatalog);
            testCase = ConformanceLoweringHelper.LowerCase(testCase, ConformanceLoweringHelper.DefaultCatalog);
        }

        JsonArray ToExpectedArray(IEnumerable<StreamPart> parts)
        {
            var arr = ConformanceLoweringHelper.PartsToJsonArray(parts);
            if (version == "v0.9-lowered")
            {
                arr = ConformanceLoweringHelper.LiftParts(
                    arr,
                    join: isExpress,
                    injectedCatalogId: isExpress ? null : injId);
            }

            return arr;
        }

        var args = testCase["args"] as JsonObject ?? new JsonObject();
        var wrapped = !args.ContainsKey("wrapped") || ConformanceTestHelper.AsBool(args["wrapped"]);
        var afterRejectedBlock = ConformanceTestHelper.AsString(args["after_rejected_block"]) ?? "end";
        var bufferIncomplete = version == "v0.9-lowered" && !isExpress && declaresV1;
        var stream = MakeParser(args, bufferIncompleteComponents: bufferIncomplete)
            .OpenStream(wrapped: wrapped, afterRejectedBlock: afterRejectedBlock);

        var label = $"{suite} [{version}] :: {caseName}";
        var chunks = new List<string>();
        var yielded = new JsonArray();

        foreach (var step in testCase["steps"]!.AsArray().OfType<JsonObject>())
        {
            var chunk = ConformanceTestHelper.AsString(step["input"]) ?? string.Empty;
            chunks.Add(chunk);
            if (step.ContainsKey("expect_error"))
            {
                var ex = Assert.ThrowsAny<Exception>(() => stream.Feed(chunk));
                ConformanceLoweringHelper.AssertExceptionMatches(step["expect_error"], ex, label);
                if (step.ContainsKey("expect_partial_results"))
                {
                    var partial = ex is A2uiError a2uiEx
                        ? a2uiEx.PartialResults.OfType<StreamPart>()
                        : [];
                    AssertJsonEqual(step["expect_partial_results"], ToExpectedArray(partial), $"{label} (partial)");
                }

                if (step.ContainsKey("expect_in_block"))
                {
                    Assert.Equal(ConformanceTestHelper.AsBool(step["expect_in_block"]), stream.IsInBlock);
                }

                return;
            }

            var stepParts = ToExpectedArray(stream.Feed(chunk));
            AssertJsonEqual(step["expect"], stepParts, $"{label} (step {chunks.Count - 1})");
            if (step.ContainsKey("expect_in_block"))
            {
                Assert.Equal(ConformanceTestHelper.AsBool(step["expect_in_block"]), stream.IsInBlock);
            }

            foreach (var p in stepParts)
            {
                yielded.Add(p?.DeepClone());
            }
        }

        if (testCase.ContainsKey("expect_error"))
        {
            ConformanceLoweringHelper.AssertErrorMatches(testCase["expect_error"], () => stream.Close(), label);
            return;
        }

        var closed = ToExpectedArray(stream.Close());
        if (testCase.ContainsKey("expect_close"))
        {
            AssertJsonEqual(testCase["expect_close"], closed, $"{label} (close)");
        }

        foreach (var p in closed)
        {
            yielded.Add(p?.DeepClone());
        }

        if (ConformanceTestHelper.AsBool(testCase["expect_matches_single_shot"]))
        {
            var freshParser = MakeParser(args);
            var singleShot = ToExpectedArray(freshParser.ParseResponse(string.Concat(chunks), wrapped: wrapped));
            AssertJsonEqual(
                ConformanceLoweringHelper.MergeTextParts(singleShot),
                ConformanceLoweringHelper.MergeTextParts(yielded),
                $"{label} (matches single shot)");
        }
    }

    [Theory]
    [MemberData(nameof(PromptGeneratorCases))]
    public void PromptGenerator_Conformance(string suite, int index, string caseName, string version)
    {
        var testCase = (JsonObject)GetCase(suite, index).DeepClone();
        RunFormatCase(testCase, suite, caseName, version);
    }

    [Theory]
    [MemberData(nameof(MultiCatalogCases))]
    public void MultiCatalogFormats_Conformance(string suite, int index, string caseName)
    {
        var testCase = (JsonObject)GetCase(suite, index).DeepClone();
        RunFormatCase(testCase, suite, caseName, "v1.0");
    }

    [Theory]
    [MemberData(nameof(RequestProcessorCases))]
    public void RequestProcessor_Conformance(string suite, int index, string caseName, string version)
    {
        var testCase = (JsonObject)GetCase(suite, index).DeepClone();
        RunFormatCase(testCase, suite, caseName, version);
    }

    [Fact]
    public void V1OnlyCases_AllExistInSuites()
    {
        var agentRoot = ConformanceTestHelper.ResolveConformancePath("agent");
        var allCaseNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var yamlPath in Directory.EnumerateFiles(agentRoot, "*.yaml", SearchOption.AllDirectories))
        {
            var rel = "agent/" + Path.GetRelativePath(agentRoot, yamlPath).Replace('\\', '/');
            var rootNode = ConformanceTestHelper.LoadYamlNode(ConformanceTestHelper.ResolveConformancePath(rel));
            var items = rootNode switch
            {
                JsonArray arr => arr.OfType<JsonObject>(),
                JsonObject obj when obj["cases"] is JsonArray casesArr => casesArr.OfType<JsonObject>(),
                _ => [],
            };
            foreach (var c in items)
            {
                var name = ConformanceTestHelper.AsString(c["name"]);
                if (!string.IsNullOrEmpty(name))
                {
                    allCaseNames.Add(name);
                }
            }
        }

        var missing = ConformanceLoweringHelper.V1OnlyCases.Keys
            .Where(name => !allCaseNames.Contains(name))
            .ToList();
        Assert.Empty(missing);
    }

    private static void RunFormatCase(JsonObject testCase, string suite, string caseName, string version)
    {
        var isLowered = version == "v0.9-lowered";
        var origMessages = testCase["messages"]?.DeepClone() as JsonArray;
        var origArgs = testCase["args"] as JsonObject ?? new JsonObject();
        var effectiveFormat = ConformanceTestHelper.AsString(origArgs["format_override"])
                              ?? ConformanceTestHelper.AsString(origArgs["format"])
                              ?? "express";
        var isExpress = effectiveFormat == "express";
        string? injId = null;

        if (isLowered)
        {
            if (ConformanceLoweringHelper.V09SkipReason(suite, testCase) is not null)
            {
                return;
            }

            injId = ConformanceLoweringHelper.InjectedCatalogId(testCase, ConformanceLoweringHelper.DefaultCatalog);
            testCase = ConformanceLoweringHelper.LowerCase(testCase, ConformanceLoweringHelper.DefaultCatalog);
        }

        var action = ConformanceTestHelper.AsString(testCase["action"]);
        var args = testCase["args"] as JsonObject ?? new JsonObject();
        var label = $"{suite} [{version}] :: {caseName}";

        switch (action)
        {
            case "compile":
            {
                var parser = MakeParser(args);
                var payload = ConformanceTestHelper.AsString(testCase["input"]) ?? string.Empty;
                if (testCase.ContainsKey("expect_error"))
                {
                    ConformanceLoweringHelper.AssertErrorMatches(testCase["expect_error"], () => CompileChecked(parser, payload), label);
                    return;
                }

                var compiled = new JsonArray(CompileChecked(parser, payload).Select(m => m.DeepClone()).ToArray());
                if (isLowered)
                {
                    compiled = ConformanceLoweringHelper.LiftMessages(
                        compiled.OfType<JsonObject>(),
                        join: isExpress,
                        injectedCatalogId: isExpress ? null : injId);
                }

                AssertJsonEqual(
                    SortComponentsById(testCase["expect"]!.AsArray()),
                    SortComponentsById(compiled),
                    label);
                break;
            }
            case "decompile":
            {
                var parser = MakeParser(args);
                var messages = MessageHelpers.ToMessageModels(testCase["messages"]!.AsArray().OfType<JsonObject>());
                if (testCase.ContainsKey("expect_error"))
                {
                    ConformanceLoweringHelper.AssertErrorMatches(testCase["expect_error"], () => parser.Decompile(messages), label);
                    return;
                }

                var notation = parser.Decompile(messages);
                ExpectSnippet(notation, testCase["expect_contains"] as JsonArray, testCase["expect_absent"] as JsonArray, label);
                if (ConformanceTestHelper.AsBool(testCase["expect_round_trip"]))
                {
                    var recompiled = new JsonArray(CompileChecked(parser, notation).Select(m => m.DeepClone()).ToArray());
                    if (isLowered)
                    {
                        recompiled = ConformanceLoweringHelper.LiftMessages(
                            recompiled.OfType<JsonObject>(),
                            join: isExpress,
                            injectedCatalogId: isExpress ? null : injId);
                    }

                    AssertJsonEqual(
                        SortComponentsById(origMessages!),
                        SortComponentsById(recompiled),
                        $"{label} (round-trip)");
                }

                if (testCase.ContainsKey("expect_recompiled"))
                {
                    var recompiled = new JsonArray(parser.Compile(notation).Select(m => m.DeepClone()).ToArray());
                    if (isLowered)
                    {
                        recompiled = ConformanceLoweringHelper.LiftMessages(
                            recompiled.OfType<JsonObject>(),
                            join: isExpress,
                            injectedCatalogId: isExpress ? null : injId);
                    }

                    AssertJsonEqual(
                        SortComponentsById(testCase["expect_recompiled"]!.AsArray()),
                        SortComponentsById(recompiled),
                        $"{label} (recompiled)");
                }

                break;
            }
            case "parse_response":
            {
                var parser = MakeParser(args);
                var input = ConformanceTestHelper.AsString(testCase["input"]) ?? string.Empty;
                if (testCase.ContainsKey("expect_error"))
                {
                    ConformanceLoweringHelper.AssertErrorMatches(testCase["expect_error"], () => parser.ParseResponse(input), label);
                    return;
                }

                var actual = ConformanceLoweringHelper.PartsToJsonArray(parser.ParseResponse(input));
                if (isLowered)
                {
                    actual = ConformanceLoweringHelper.LiftParts(
                        actual,
                        join: isExpress,
                        injectedCatalogId: isExpress ? null : injId);
                }

                AssertJsonEqual(testCase["expect"], actual, label);
                break;
            }
            case "generate_prompt_snippet":
            {
                if (testCase.ContainsKey("expect_error"))
                {
                    ConformanceLoweringHelper.AssertErrorMatches(
                        testCase["expect_error"],
                        () => MakeFormat(args, lowerExamples: isLowered).PromptGenerator.Generate(),
                        label);
                    return;
                }

                var fmt = MakeFormat(args, lowerExamples: isLowered);
                var snippet = fmt.PromptGenerator.Generate();
                if (testCase.ContainsKey("expect_file"))
                {
                    var expectRel = ConformanceTestHelper.AsString(testCase["expect_file"])!;
                    var expectedText = File.ReadAllText(ConformanceTestHelper.ResolveConformancePath(expectRel))
                        .Replace("\r\n", "\n", StringComparison.Ordinal);
                    Assert.Equal(expectedText, snippet.Replace("\r\n", "\n", StringComparison.Ordinal));
                }

                ExpectSnippet(snippet, testCase["expect_contains"] as JsonArray, testCase["expect_absent"] as JsonArray, label);
                if (testCase["expect_callable_functions"] is JsonArray expCallableArr)
                {
                    var expectedCallable = expCallableArr.Select(x => ConformanceTestHelper.AsString(x)!).ToList();
                    var actualCallable = CatalogHelpers.GetAgentCallableFunctions(ConformanceLoweringHelper.CatalogsFor(args));
                    Assert.Equal(expectedCallable, actualCallable);
                    foreach (var fnName in expectedCallable)
                    {
                        Assert.Contains(fnName, snippet, StringComparison.Ordinal);
                    }
                }

                if (ConformanceTestHelper.AsBool(testCase["expect_deterministic"]))
                {
                    Assert.Equal(snippet, fmt.PromptGenerator.Generate());
                }

                break;
            }
            case "create_format":
            {
                if (testCase.ContainsKey("expect_error"))
                {
                    ConformanceLoweringHelper.AssertErrorMatches(
                        testCase["expect_error"],
                        () => MakeFormat(args, lowerExamples: isLowered),
                        label);
                    return;
                }

                var fmt = MakeFormat(args, lowerExamples: isLowered);
                var expect = testCase["expect"] as JsonObject ?? new JsonObject();
                if (ConformanceTestHelper.AsBool(expect["parsers_are_distinct"]))
                {
                    Assert.NotSame(fmt.CreateParser(), fmt.CreateParser());
                }

                if (ConformanceTestHelper.AsBool(expect["parser_state_isolated"]))
                {
                    var rawChunks = args["probe_chunks"]!.AsArray()
                        .Select(c => ConformanceTestHelper.AsString(c)!)
                        .ToList();
                    var chunks = isLowered && !isExpress
                        ? rawChunks.Select(c => ConformanceLoweringHelper.LowerText(c)).ToList()
                        : rawChunks;

                    List<JsonArray> ReadAll(FormatParser p)
                    {
                        var stream = p.OpenStream();
                        return chunks
                            .Select(ch => ConformanceLoweringHelper.PartsToJsonArray(stream.Feed(ch)))
                            .ToList();
                    }

                    var first = ReadAll(fmt.CreateParser());
                    Assert.Contains(first, arr => arr.Count > 0);
                    var second = ReadAll(fmt.CreateParser());
                    Assert.Equal(first.Count, second.Count);
                    for (var i = 0; i < first.Count; i++)
                    {
                        AssertJsonEqual(first[i], second[i], $"{label} (isolated chunk {i})");
                    }
                }

                var snippet = fmt.PromptGenerator.Generate();
                ExpectSnippet(
                    snippet,
                    expect["prompt_snippet_contains"] as JsonArray,
                    expect["prompt_snippet_absent"] as JsonArray,
                    label);
                break;
            }
            case "create_processor":
            {
                RunCreateProcessorCase(testCase, label, isLowered, isExpress, injId);
                break;
            }
            default:
                throw new InvalidOperationException($"Unknown format case action: {action}");
        }
    }

    private static void RunCreateProcessorCase(
        JsonObject testCase,
        string label,
        bool isLowered,
        bool isExpress,
        string? injId)
    {
        var args = testCase["args"] as JsonObject ?? new JsonObject();
        var configs = args["catalogs"]!.AsArray()
            .Select(ConformanceLoweringHelper.CatalogConfigFromDocument)
            .ToList();
        var before = DescribeConfigs(configs);
        var defaultCatId = configs.Count > 0 ? configs[0].TransformedCatalog.CatalogId : null;
        var loadedExamples = ConformanceLoweringHelper.LoadExamples(
            args["examples"] as JsonArray,
            lower: isLowered,
            defaultCatalogId: defaultCatId);

        var allowedMessages = args["allowed_messages"] is JsonArray amArr
            ? amArr.Select(x => ConformanceTestHelper.AsString(x)!).ToList()
            : null;
        var progressiveKeys = args["progressive_keys"] is JsonArray pkArr
            ? pkArr.Select(x => ConformanceTestHelper.AsString(x)!).ToList()
            : null;

        var baseFactory = args["format"] is JsonValue fv && fv.TryGetValue<string>(out var fmtName)
            ? FactoryFor(fmtName, allowedMessages, progressiveKeys)
            : null;
        var overrideFactory = args["format_override"] is JsonValue ov && ov.TryGetValue<string>(out var ovName)
            ? FactoryFor(ovName, allowedMessages, progressiveKeys)
            : null;

        var acceptsInline = args.ContainsKey("accepts_inline_catalogs") &&
                            ConformanceTestHelper.AsBool(args["accepts_inline_catalogs"]);

        var generator = new A2uiGenerator(
            catalogs: configs,
            examples: loadedExamples,
            inferenceFormatFactory: baseFactory,
            acceptsInlineCatalogs: acceptsInline);

        (A2uiRequestProcessor Processor, string Snippet) Create()
        {
            var proc = generator.CreateProcessor(
                args["renderer_capabilities"],
                inferenceFormatFactory: overrideFactory);
            var snip = proc.PromptSnippet;
            return (proc, snip);
        }

        if (testCase.ContainsKey("expect_error"))
        {
            ConformanceLoweringHelper.AssertErrorMatches(testCase["expect_error"], () => Create(), label);
            return;
        }

        var (processor, snippet) = Create();
        var active = processor.ActiveCatalogs;
        var expect = testCase["expect"] as JsonObject ?? new JsonObject();

        if (expect["active_catalog_ids"] is JsonArray expectedIdsArr)
        {
            var expectedIds = expectedIdsArr.Select(x => ConformanceTestHelper.AsString(x)!).ToList();
            Assert.Equal(expectedIds, active.Select(c => c.CatalogId).ToList());
        }

        if (expect["catalogs"] is JsonArray expectedCats)
        {
            for (var i = 0; i < Math.Min(active.Count, expectedCats.Count); i++)
            {
                ExpectCatalog(active[i], expectedCats[i]!.AsObject(), isLowered, label);
            }
        }

        ExpectSnippet(
            snippet,
            expect["prompt_snippet_contains"] as JsonArray,
            expect["prompt_snippet_absent"] as JsonArray,
            label);

        if (ConformanceTestHelper.AsBool(expect["generator_catalogs_unchanged"]))
        {
            Assert.Equal(before, DescribeConfigs(generator.Catalogs));
        }

        void CheckParts(IEnumerable<StreamPart> actualParts, JsonNode? expectedParts, string stepLabel)
        {
            var actualArr = ConformanceLoweringHelper.PartsToJsonArray(actualParts);
            if (isLowered)
            {
                actualArr = ConformanceLoweringHelper.LiftParts(
                    actualArr,
                    join: isExpress,
                    injectedCatalogId: isExpress ? null : injId);
            }

            AssertJsonEqual(expectedParts, actualArr, stepLabel);
        }

        if (testCase["then_parse"] is JsonObject thenParse)
        {
            var rawInput = ConformanceTestHelper.AsString(thenParse["input"]) ?? string.Empty;
            var catId = rawInput.Contains("\"catalogId\"", StringComparison.Ordinal) ? null : injId;
            var parseInput = isLowered && !isExpress
                ? ConformanceLoweringHelper.LowerText(rawInput, catId)
                : rawInput;

            if (thenParse.ContainsKey("expect_error"))
            {
                ConformanceLoweringHelper.AssertErrorMatches(
                    thenParse["expect_error"],
                    () => processor.ParseResponse(parseInput),
                    $"{label} (then_parse)");
            }
            else
            {
                CheckParts(processor.ParseResponse(parseInput), thenParse["expect"], $"{label} (then_parse)");
            }
        }

        if (testCase["then_stream"] is JsonObject thenStream)
        {
            var steps = thenStream["steps"]!.AsArray().OfType<JsonObject>().ToList();
            var fullText = string.Concat(steps.Select(s => ConformanceTestHelper.AsString(s["input"]) ?? string.Empty));
            var catId = fullText.Contains("\"catalogId\"", StringComparison.Ordinal) ? null : injId;
            var stream = processor.OpenStream();

            for (var i = 0; i < steps.Count; i++)
            {
                var step = steps[i];
                var rawChunk = ConformanceTestHelper.AsString(step["input"]) ?? string.Empty;
                var chunk = isLowered && !isExpress
                    ? ConformanceLoweringHelper.LowerText(rawChunk, catId)
                    : rawChunk;
                if (step.ContainsKey("expect_error"))
                {
                    ConformanceLoweringHelper.AssertErrorMatches(
                        step["expect_error"],
                        () => stream.Feed(chunk),
                        $"{label} (then_stream step {i})");
                    return;
                }

                CheckParts(stream.Feed(chunk), step["expect"], $"{label} (then_stream step {i})");
            }

            if (thenStream.ContainsKey("expect_error"))
            {
                ConformanceLoweringHelper.AssertErrorMatches(
                    thenStream["expect_error"],
                    () => stream.Close(),
                    $"{label} (then_stream close)");
                return;
            }

            var closed = stream.Close();
            if (thenStream.ContainsKey("expect_close"))
            {
                CheckParts(closed, thenStream["expect_close"], $"{label} (then_stream close)");
            }
        }
    }

    private static List<(string CatalogId, string Components, string Functions)> DescribeConfigs(
        IEnumerable<CatalogConfig> configs)
    {
        return configs.Select(c =>
        {
            var cat = c.TransformedCatalog;
            var comps = string.Join(",", cat.Components.Keys.OrderBy(x => x, StringComparer.Ordinal));
            var funcs = string.Join(",", cat.Functions.Keys.OrderBy(x => x, StringComparer.Ordinal));
            return (cat.CatalogId, comps, funcs);
        }).ToList();
    }

    private static void ExpectCatalog(A2uiCatalog catalog, JsonObject expected, bool isLowered, string label)
    {
        if (expected.ContainsKey("catalog_id"))
        {
            Assert.Equal(ConformanceTestHelper.AsString(expected["catalog_id"]), catalog.CatalogId);
        }

        if (expected.ContainsKey("protocol_version") && !isLowered)
        {
            Assert.Equal(ConformanceTestHelper.AsString(expected["protocol_version"]), catalog.Version.Value());
        }

        if (expected["components"] is JsonArray expComps)
        {
            var expectedList = expComps.Select(x => ConformanceTestHelper.AsString(x)!).Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.Ordinal).ToList();
            var actualList = catalog.Components.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList();
            Assert.True(expectedList.SequenceEqual(actualList),
                $"{label}: catalog '{catalog.CatalogId}' components mismatch. Expected [{string.Join(", ", expectedList)}], got [{string.Join(", ", actualList)}]");
        }

        if (expected["functions"] is JsonArray expFuncs)
        {
            var expectedList = expFuncs.Select(x => ConformanceTestHelper.AsString(x)!).Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.Ordinal).ToList();
            var actualList = catalog.Functions.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList();
            Assert.True(expectedList.SequenceEqual(actualList),
                $"{label}: catalog '{catalog.CatalogId}' functions mismatch. Expected [{string.Join(", ", expectedList)}], got [{string.Join(", ", actualList)}]");
        }
    }

    private static List<JsonObject> CompileChecked(FormatParser parser, string content)
    {
        List<JsonObject> messages;
        try
        {
            messages = parser.Compile(content);
        }
        catch (A2uiError)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new A2uiCompilationError($"Failed to compile A2UI block: {ex.Message}", content, innerException: ex);
        }

        RendererState.ValidatePayload(parser.Catalogs, messages);
        return MessageHelpers.ToMessageModels(messages);
    }

    private static FormatParser MakeParser(JsonObject args, bool bufferIncompleteComponents = false)
    {
        var formatName = ConformanceTestHelper.AsString(args["format"])!;
        var catalogs = ConformanceLoweringHelper.CatalogsFor(args);
        var allowedMessages = args["allowed_messages"] is JsonArray am
            ? am.Select(x => ConformanceTestHelper.AsString(x)!).ToList()
            : null;
        var progressiveKeys = args["progressive_keys"] is JsonArray pk
            ? pk.Select(x => ConformanceTestHelper.AsString(x)!).ToList()
            : null;

        return FormatFor(
            formatName,
            catalogs,
            examples: null,
            allowedMessages: allowedMessages,
            progressiveKeys: progressiveKeys,
            bufferIncompleteComponents: bufferIncompleteComponents).CreateParser();
    }

    private static InferenceFormat MakeFormat(JsonObject args, bool lowerExamples = false)
    {
        var catalogs = args.ContainsKey("catalogs") || args.ContainsKey("catalog")
            ? ConformanceLoweringHelper.CatalogsFor(args)
            : throw new A2uiCatalogError("At least one active catalog is required.");

        if (catalogs.Count == 0)
        {
            throw new A2uiCatalogError("At least one active catalog is required.");
        }

        var loadedExamples = ConformanceLoweringHelper.LoadExamples(
            args["examples"] as JsonArray,
            lower: lowerExamples,
            defaultCatalogId: catalogs[0].CatalogId);
        var allowedMessages = args["allowed_messages"] is JsonArray am
            ? am.Select(x => ConformanceTestHelper.AsString(x)!).ToList()
            : null;
        var progressiveKeys = args["progressive_keys"] is JsonArray pk
            ? pk.Select(x => ConformanceTestHelper.AsString(x)!).ToList()
            : null;

        return FormatFor(
            ConformanceTestHelper.AsString(args["format"])!,
            catalogs,
            examples: loadedExamples,
            allowedMessages: allowedMessages,
            progressiveKeys: progressiveKeys);
    }

    private static InferenceFormat FormatFor(
        string formatName,
        IReadOnlyList<A2uiCatalog> catalogs,
        IReadOnlyList<IReadOnlyList<JsonObject>>? examples = null,
        IReadOnlyList<string>? allowedMessages = null,
        IReadOnlyList<string>? progressiveKeys = null,
        bool bufferIncompleteComponents = false)
    {
        return formatName switch
        {
            "express" => new ExpressFormat(
                catalogs,
                examples: examples,
                allowedMessages: allowedMessages,
                surfaceId: ConformanceLoweringHelper.ConformanceSurfaceId,
                version: CatalogHelpers.CatalogsProtocolVersion(catalogs),
                progressiveKeys: progressiveKeys),
            "direct_json" => new DirectJsonFormat(
                catalogs,
                examples: examples,
                allowedMessages: allowedMessages,
                progressiveKeys: progressiveKeys,
                bufferIncompleteComponents: bufferIncompleteComponents),
            _ => throw new InvalidOperationException($"Unknown inference format: {formatName}"),
        };
    }

    private static InferenceFormatFactory FactoryFor(
        string formatName,
        IReadOnlyList<string>? allowedMessages,
        IReadOnlyList<string>? progressiveKeys)
    {
        return formatName switch
        {
            "express" => new ExpressFormatFactory(
                allowedMessages: allowedMessages,
                surfaceId: ConformanceLoweringHelper.ConformanceSurfaceId,
                progressiveKeys: progressiveKeys),
            "direct_json" => new DirectJsonFormatFactory(
                allowedMessages: allowedMessages,
                progressiveKeys: progressiveKeys),
            _ => throw new InvalidOperationException($"Unknown inference format: {formatName}"),
        };
    }

    private static JsonArray RawPartsToJsonArray(IReadOnlyList<RawResponsePart> parts)
    {
        var arr = new JsonArray();
        foreach (var raw in parts)
        {
            switch (raw.Part)
            {
                case TextPart tp:
                    arr.Add(new JsonObject { ["text"] = tp.Text });
                    break;
                case RawA2uiPart rp:
                {
                    var obj = new JsonObject { ["a2ui_raw"] = rp.A2uiRaw };
                    if (!raw.IsFinal)
                    {
                        obj["is_final"] = false;
                    }

                    arr.Add(obj);
                    break;
                }
                default:
                    throw new InvalidOperationException($"Unexpected raw part type: {raw.Part.GetType().Name}");
            }
        }

        return arr;
    }

    private static JsonArray WithoutFinalFlags(JsonArray expected)
    {
        var arr = new JsonArray();
        foreach (var item in expected)
        {
            if (item is JsonObject obj)
            {
                var copy = new JsonObject();
                foreach (var kv in obj)
                {
                    if (kv.Key == "is_final" && kv.Value is JsonValue jv && jv.TryGetValue<bool>(out var b) && b)
                    {
                        continue;
                    }

                    copy[kv.Key] = kv.Value?.DeepClone();
                }

                arr.Add(copy);
            }
            else
            {
                arr.Add(item?.DeepClone());
            }
        }

        return arr;
    }

    private static List<RawResponsePart> ToRawParts(JsonArray partsArr)
    {
        var result = new List<RawResponsePart>();
        foreach (var obj in partsArr.OfType<JsonObject>())
        {
            var isFinal = !obj.ContainsKey("is_final") || ConformanceTestHelper.AsBool(obj["is_final"]);
            if (obj.ContainsKey("text"))
            {
                result.Add(new RawResponsePart(new TextPart(ConformanceTestHelper.AsString(obj["text"])!), isFinal));
            }
            else if (obj.ContainsKey("a2ui_raw"))
            {
                result.Add(new RawResponsePart(new RawA2uiPart(ConformanceTestHelper.AsString(obj["a2ui_raw"])!), isFinal));
            }
            else
            {
                throw new InvalidOperationException($"Invalid raw part object: {obj.ToJsonString()}");
            }
        }

        return result;
    }

    private static JsonArray SortComponentsById(JsonArray messages)
    {
        var result = new JsonArray();
        foreach (var node in messages)
        {
            if (node is not JsonObject msg)
            {
                result.Add(node?.DeepClone());
                continue;
            }

            var copy = (JsonObject)msg.DeepClone();
            foreach (var key in new[] { "createSurface", "updateComponents" })
            {
                if (copy[key] is JsonObject body && body["components"] is JsonArray comps)
                {
                    var sorted = comps
                        .Select(c => c?.DeepClone())
                        .OrderBy(c => c is JsonObject co && co["id"] is JsonValue idVal ? idVal.ToString() : string.Empty, StringComparer.Ordinal)
                        .ToArray();
                    body["components"] = new JsonArray(sorted);
                }
            }

            result.Add(copy);
        }

        return result;
    }

    private static JsonNode? ResolvePointer(JsonNode root, string pointer)
    {
        var current = root;
        foreach (var token in pointer.Trim('/').Split('/'))
        {
            current = current switch
            {
                JsonArray arr => arr[int.Parse(token)]!,
                JsonObject obj => obj[token]!,
                _ => throw new InvalidOperationException($"Cannot traverse pointer '{pointer}' on {current.GetType().Name}."),
            };
        }

        return current;
    }

    private static void DeletePointer(JsonNode root, string pointer)
    {
        var tokens = pointer.Trim('/').Split('/');
        var current = root;
        for (var i = 0; i < tokens.Length - 1; i++)
        {
            var token = tokens[i];
            current = current switch
            {
                JsonArray arr => arr[int.Parse(token)]!,
                JsonObject obj => obj[token]!,
                _ => throw new InvalidOperationException($"Cannot traverse pointer '{pointer}'."),
            };
        }

        var last = tokens[^1];
        switch (current)
        {
            case JsonArray arr:
                arr.RemoveAt(int.Parse(last));
                break;
            case JsonObject obj:
                obj.Remove(last);
                break;
            default:
                throw new InvalidOperationException($"Cannot delete pointer '{pointer}'.");
        }
    }

    private static void ExpectSnippet(string text, JsonArray? contains, JsonArray? absent, string label)
    {
        if (contains is not null)
        {
            foreach (var node in contains)
            {
                var fragment = ConformanceTestHelper.AsString(node)!;
                Assert.True(
                    text.Contains(fragment, StringComparison.Ordinal),
                    $"{label}: Expected fragment '{fragment}' in snippet:\n{text}");
            }
        }

        if (absent is not null)
        {
            foreach (var node in absent)
            {
                var fragment = ConformanceTestHelper.AsString(node)!;
                Assert.False(
                    text.Contains(fragment, StringComparison.Ordinal),
                    $"{label}: Unexpected fragment '{fragment}' in snippet:\n{text}");
            }
        }
    }

    private static void AssertJsonEqual(JsonNode? expected, JsonNode? actual, string label)
    {
        if (JsonNodesEqual(expected, actual))
        {
            return;
        }

        Assert.Fail(
            $"{label}: JSON mismatch.\n" +
            $"Expected:\n{expected?.ToJsonString(IndentedJson) ?? "null"}\n" +
            $"Actual:\n{actual?.ToJsonString(IndentedJson) ?? "null"}");
    }

    private static bool JsonNodesEqual(JsonNode? a, JsonNode? b)
    {
        if (a is null && b is null)
        {
            return true;
        }

        if (a is null || b is null)
        {
            return false;
        }

        if (a is JsonObject objA && b is JsonObject objB)
        {
            if (objA.Count != objB.Count)
            {
                return false;
            }

            foreach (var kv in objA)
            {
                if (!objB.TryGetPropertyValue(kv.Key, out var propB) || !JsonNodesEqual(kv.Value, propB))
                {
                    return false;
                }
            }

            return true;
        }

        if (a is JsonArray arrA && b is JsonArray arrB)
        {
            if (arrA.Count != arrB.Count)
            {
                return false;
            }

            for (var i = 0; i < arrA.Count; i++)
            {
                if (!JsonNodesEqual(arrA[i], arrB[i]))
                {
                    return false;
                }
            }

            return true;
        }

        if (a is JsonValue valA && b is JsonValue valB)
        {
            if (JsonNode.DeepEquals(valA, valB))
            {
                return true;
            }

            if (TryGetNumeric(valA, out var numA) && TryGetNumeric(valB, out var numB))
            {
                return Math.Abs(numA - numB) == 0.0;
            }
        }

        return false;
    }

    private static bool TryGetNumeric(JsonValue val, out double number)
    {
        if (val.TryGetValue<bool>(out _))
        {
            number = 0;
            return false;
        }

        if (val.TryGetValue<long>(out var l))
        {
            number = l;
            return true;
        }

        if (val.TryGetValue<double>(out var d))
        {
            number = d;
            return true;
        }

        if (val.TryGetValue<decimal>(out var m))
        {
            number = (double)m;
            return true;
        }

        number = 0;
        return false;
    }
}
