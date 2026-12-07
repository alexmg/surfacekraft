using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Rpc;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

public sealed class AgentFunctionsConformanceTests
{
    private const string Suite = "agent/agent_functions.yaml";

    private static readonly HashSet<string> RejectedCallCodes = new(StringComparer.Ordinal)
    {
        RpcErrorCodes.InvalidFunctionCall,
        RpcErrorCodes.UnknownFunction,
    };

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
    public async Task AgentFunctions_Conformance(int index, string caseName)
    {
        var testCase = Cases.Value[index];
        var action = ConformanceTestHelper.AsString(testCase["action"])
            ?? throw new InvalidOperationException($"Case '{caseName}' is missing 'action'.");

        switch (action)
        {
            case "declare_agent_functions":
                RunDeclare(testCase, caseName);
                break;
            case "handle_agent_function":
                await RunHandleAsync(testCase, caseName);
                break;
            case "validate_payload":
                RunValidate(testCase, caseName);
                break;
            case "process_renderer_message":
                await RunProcessAsync(testCase, caseName);
                break;
            default:
                throw new InvalidOperationException($"Unhandled conformance action '{action}' in '{caseName}'.");
        }
    }

    private static void RunDeclare(JsonObject testCase, string caseName)
    {
        var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();
        var entry = ConformanceTestHelper.AsObject(args["catalog"])!;
        var calls = new List<string>();

        if (testCase.TryGetPropertyValue("expect_error", out var expectError) && expectError is not null)
        {
            var ex = Assert.ThrowsAny<Exception>(() => BuildCatalog(entry, calls));
            AssertCategoryError(ex, expectError, caseName);
            Assert.Empty(calls);
            return;
        }

        var catalog = BuildCatalog(entry, calls);
        var expected = ConformanceTestHelper.AsObject(testCase["expect"])!;

        var expectedFunctions = ExpectedStringSet(expected["functions"]);
        var expectedAgentFunctions = ExpectedStringSet(expected["agent_functions"]);
        var expectedDocFunctions = ExpectedStringSet(expected["document_functions"]);

        Assert.Equal(expectedFunctions, catalog.Functions.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        Assert.Equal(expectedAgentFunctions, catalog.AgentFunctions.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());

        var docFunctionsObj = catalog.ToJson()["functions"] as JsonObject;
        var actualDocFunctions = docFunctionsObj is null
            ? Array.Empty<string>()
            : docFunctionsObj.Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        Assert.Equal(expectedDocFunctions, actualDocFunctions);
        Assert.Empty(calls);
    }

    private static async Task RunHandleAsync(JsonObject testCase, string caseName)
    {
        var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();
        var catalogEntries = (args["catalogs"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        var calls = new List<string>();

        RendererToAgentMessageProcessor Build() =>
            new(catalogEntries.Select(e => BuildCatalog(e, calls)));

        if (testCase.TryGetPropertyValue("expect_error", out var expectError) && expectError is not null)
        {
            var ex = await Assert.ThrowsAnyAsync<Exception>(() => Build().ProcessAsync(args["message"]?.DeepClone()));
            AssertCategoryError(ex, expectError, caseName);
            Assert.Empty(calls);
            return;
        }

        var processor = Build();
        var result = await processor.ProcessAsync(args["message"]?.DeepClone());
        Assert.True(result.Handled, $"{caseName}: expected message to be handled.");
        Assert.Single(result.Replies);

        var reply = result.Replies[0];
        Assert.Equal(new[] { "agentFunctionResponse", "version" }, reply.Select(k => k.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray());
        Assert.Equal("1.0", ConformanceTestHelper.AsString(reply["version"]));

        var response = ConformanceTestHelper.AsObject(reply["agentFunctionResponse"])!;
        var expected = ConformanceTestHelper.AsObject(testCase["expect"])!;
        Assert.Equal(ConformanceTestHelper.AsString(expected["functionCallId"]), ConformanceTestHelper.AsString(response["functionCallId"]));

        if (expected["error"] is JsonObject expectedErr)
        {
            Assert.Equal(new[] { "error", "functionCallId" }, response.Select(k => k.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray());
            var actualErr = ConformanceTestHelper.AsObject(response["error"])!;
            AssertErrorObjectMatches(actualErr, expectedErr, caseName);
            if (RejectedCallCodes.Contains(ConformanceTestHelper.AsString(actualErr["code"]) ?? string.Empty))
            {
                Assert.Empty(calls);
            }
        }
        else
        {
            Assert.Equal(new[] { "functionCallId", "value" }, response.Select(k => k.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray());
            AssertJsonEquals(expected["value"], response["value"], caseName);
        }
    }

    private static void RunValidate(JsonObject testCase, string caseName)
    {
        var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();
        var catalogEntries = (args["catalogs"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        var calls = new List<string>();
        var messages = args["messages"]?.DeepClone();

        List<A2uiCatalog> Build() => catalogEntries.Select(e => BuildCatalog(e, calls)).ToList();

        if (testCase.TryGetPropertyValue("expect_error", out var expectError) && expectError is not null)
        {
            var ex = Assert.ThrowsAny<Exception>(() => RendererState.ValidatePayload(Build(), messages));
            AssertCategoryError(ex, expectError, caseName);
            Assert.Empty(calls);
            return;
        }

        Assert.True(ConformanceTestHelper.AsBool(testCase["expect_valid"]));
        RendererState.ValidatePayload(Build(), messages);
        Assert.Empty(calls);
    }

    private static async Task RunProcessAsync(JsonObject testCase, string caseName)
    {
        var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();
        var received = new List<(string Kind, JsonObject Envelope)>();
        var calls = new List<string>();

        Func<JsonObject, bool>? onAction = null;
        Func<JsonObject, bool>? onError = null;
        Func<JsonObject, bool>? onRendererResponse = null;

        if (args["callbacks"] is JsonArray callbacksArr)
        {
            foreach (var entry in callbacksArr)
            {
                string kind;
                var declines = false;
                if (entry is JsonValue jv && jv.TryGetValue<string>(out var s))
                {
                    kind = s;
                }
                else if (entry is JsonObject obj)
                {
                    kind = ConformanceTestHelper.AsString(obj["kind"])!;
                    declines = ConformanceTestHelper.AsBool(obj["declines"]);
                }
                else
                {
                    throw new InvalidOperationException($"Invalid callback spec in '{caseName}'.");
                }

                Func<JsonObject, bool> cb = body =>
                {
                    var envelope = new JsonObject
                    {
                        ["version"] = A2uiConstants.Version10,
                        [kind] = body.DeepClone(),
                    };
                    received.Add((kind, envelope));
                    return !declines;
                };

                switch (kind)
                {
                    case "action":
                        onAction = cb;
                        break;
                    case "error":
                        onError = cb;
                        break;
                    case "rendererFunctionResponse":
                        onRendererResponse = cb;
                        break;
                    default:
                        throw new InvalidOperationException($"Unknown callback kind '{kind}'.");
                }
            }
        }

        var entries = new List<JsonObject>();
        if (args["catalogs"] is JsonArray cats)
        {
            entries.AddRange(cats.OfType<JsonObject>());
        }
        else if (args["catalog"] is JsonObject singleCat)
        {
            entries.Add(singleCat);
        }

        RendererToAgentMessageProcessor Build() =>
            new(
                entries.Select(e => BuildCatalog(e, calls)),
                onAction: onAction,
                onError: onError,
                onRendererFunctionResponse: onRendererResponse);

        if (testCase.TryGetPropertyValue("expect_error", out var expectError) && expectError is not null)
        {
            var ex = await Assert.ThrowsAnyAsync<Exception>(() => Build().ProcessAsync(args["message"]?.DeepClone()));
            AssertCategoryError(ex, expectError, caseName);
            Assert.Empty(received);
            Assert.Empty(calls);
            return;
        }

        var processor = Build();
        var result = await processor.ProcessAsync(args["message"]?.DeepClone());
        var expected = ConformanceTestHelper.AsObject(testCase["expect"])!;

        Assert.Equal(ConformanceTestHelper.AsBool(expected["handled"]), result.Handled);

        var expectedReplies = (expected["replies"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        Assert.Equal(expectedReplies.Count, result.Replies.Count);
        for (var i = 0; i < expectedReplies.Count; i++)
        {
            AssertReplyMatches(result.Replies[i], expectedReplies[i], caseName);
        }

        if (expectedReplies.Any(r =>
            r["agentFunctionResponse"] is JsonObject resp &&
            resp["error"] is JsonObject err &&
            RejectedCallCodes.Contains(ConformanceTestHelper.AsString(err["code"]) ?? string.Empty)))
        {
            Assert.Empty(calls);
        }

        if (expected["callback"] is JsonObject expectedCb)
        {
            Assert.Single(received);
            var (actualKind, actualMsg) = received[0];
            Assert.Equal(ConformanceTestHelper.AsString(expectedCb["kind"]), actualKind);
            AssertJsonEquals(
                NormalizeTimestamps(expectedCb["message"]),
                NormalizeTimestamps(actualMsg),
                caseName);
        }
        else
        {
            Assert.Empty(received);
        }
    }

    private static A2uiCatalog BuildCatalog(JsonObject entry, List<string> calls)
    {
        var catalogNode = entry["catalog"];
        JsonObject document;
        string fallbackId;
        if (catalogNode is JsonValue pathVal && pathVal.TryGetValue<string>(out var relPath))
        {
            document = ConformanceTestHelper.LoadJsonFile(relPath);
            fallbackId = Path.GetFileNameWithoutExtension(relPath);
        }
        else if (catalogNode is JsonObject docObj)
        {
            document = (JsonObject)docObj.DeepClone();
            fallbackId = "inline";
        }
        else
        {
            throw new InvalidOperationException("Catalog entry must be a string path or JSON object.");
        }

        var catalog = new InMemoryCatalogProvider(
            document,
            protocolVersion: document.ContainsKey("protocolVersion") ? null : "1.0",
            catalogId: document.ContainsKey("catalogId") ? null : fallbackId).Load();

        var agentFunctions = new List<AgentFunction>();
        if (entry["agent_functions"] is JsonObject fnMap)
        {
            foreach (var kv in fnMap)
            {
                var decl = ConformanceTestHelper.AsObject(kv.Value)!;
                agentFunctions.Add(BuildAgentFunction(kv.Key, decl, catalog, calls));
            }
        }

        return catalog.CopyWith(agentFunctions: agentFunctions);
    }

    private static AgentFunction BuildAgentFunction(
        string key,
        JsonObject decl,
        A2uiCatalog catalog,
        List<string> calls)
    {
        var name = ConformanceTestHelper.AsString(decl["name"]) ?? key;
        var behavior = ConformanceTestHelper.AsObject(decl["behavior"])!;
        AgentFunctionAsyncHandler handler = BuildHandler(name, behavior, calls);

        if (ConformanceTestHelper.AsBool(decl["from_api"]))
        {
            var api = catalog.Functions.GetValueOrDefault(name) ?? new FunctionApi(
                name,
                returnType: ConformanceTestHelper.AsString(decl["returnType"]) ?? "any",
                schema: ConformanceTestHelper.AsObject(decl["args"]),
                description: ConformanceTestHelper.AsString(decl["description"]));
            return AgentFunction.FromApi(api, handler);
        }

        return new AgentFunction(
            name,
            handler,
            returnType: ConformanceTestHelper.AsString(decl["returnType"]) ?? "any",
            schema: ConformanceTestHelper.AsObject(decl["args"]),
            requiresUserActivation: ConformanceTestHelper.AsBool(decl["requiresUserActivation"]),
            description: ConformanceTestHelper.AsString(decl["description"]));
    }

    private static AgentFunctionAsyncHandler BuildHandler(string name, JsonObject behavior, List<string> calls)
    {
        return (args, context, _) =>
        {
            calls.Add(name);

            if (behavior.ContainsKey("returns"))
            {
                return Task.FromResult<JsonNode?>(behavior["returns"]?.DeepClone());
            }

            if (ConformanceTestHelper.AsBool(behavior["returns_args"]))
            {
                return Task.FromResult<JsonNode?>(args.DeepClone());
            }

            if (ConformanceTestHelper.AsBool(behavior["returns_context"]))
            {
                return Task.FromResult<JsonNode?>(new JsonObject
                {
                    ["catalogId"] = context.CatalogId,
                    ["surfaceId"] = context.SurfaceId,
                    ["functionCallId"] = context.FunctionCallId,
                });
            }

            if (behavior["raises"] is JsonObject failure)
            {
                var msg = ConformanceTestHelper.AsString(failure["message"]) ?? string.Empty;
                if (failure["code"] is JsonValue codeVal && codeVal.TryGetValue<string>(out var code))
                {
                    throw new A2uiRpcError(message: msg, code: code);
                }

                if (ConformanceTestHelper.AsBool(failure["validation"]))
                {
                    throw new A2uiValidationError(msg);
                }

                throw new InvalidOperationException(msg);
            }

            throw new InvalidOperationException($"Unknown agent function behavior: {behavior.ToJsonString()}");
        };
    }

    private static void AssertCategoryError(Exception ex, JsonNode expectErrorNode, string caseName)
    {
        var obj = ConformanceTestHelper.AsObject(expectErrorNode)!;
        var unknownKeys = obj.Select(kv => kv.Key).Where(k => k is not ("category" or "message")).ToList();
        Assert.True(unknownKeys.Count == 0, $"{caseName}: Unhandled expect_error keys: {string.Join(", ", unknownKeys)}");

        var category = ConformanceTestHelper.AsString(obj["category"])!;
        switch (category)
        {
            case "CatalogError":
                Assert.IsAssignableFrom<A2uiCatalogError>(ex);
                break;
            case "ValidationError":
                Assert.IsAssignableFrom<A2uiValidationError>(ex);
                break;
            default:
                throw new InvalidOperationException($"{caseName}: Unsupported error category '{category}'.");
        }

        if (obj["message"] is JsonValue msgVal && msgVal.TryGetValue<string>(out var expectedMsg))
        {
            Assert.Contains(expectedMsg, ex.Message, StringComparison.Ordinal);
        }
    }

    private static void AssertErrorObjectMatches(JsonObject actualErr, JsonObject expectedErr, string caseName)
    {
        Assert.Equal(new[] { "code", "message" }, actualErr.Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray());
        var actualMsg = ConformanceTestHelper.AsString(actualErr["message"]);
        Assert.False(string.IsNullOrEmpty(actualMsg), $"{caseName}: error message must be non-empty.");
        Assert.Equal(ConformanceTestHelper.AsString(expectedErr["code"]), ConformanceTestHelper.AsString(actualErr["code"]));
        if (expectedErr["message"] is JsonValue mv && mv.TryGetValue<string>(out var expectedSub))
        {
            Assert.Contains(expectedSub, actualMsg, StringComparison.Ordinal);
        }
    }

    private static void AssertReplyMatches(JsonObject actualReply, JsonObject expectedReply, string caseName)
    {
        Assert.Equal(
            expectedReply.Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray(),
            actualReply.Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray());

        foreach (var kv in expectedReply)
        {
            if (kv.Key == "agentFunctionResponse")
            {
                var actualResp = ConformanceTestHelper.AsObject(actualReply[kv.Key])!;
                var expectedResp = ConformanceTestHelper.AsObject(kv.Value)!;
                Assert.Equal(
                    expectedResp.Select(k => k.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray(),
                    actualResp.Select(k => k.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray());
                foreach (var inner in expectedResp)
                {
                    if (inner.Key == "error")
                    {
                        AssertErrorObjectMatches(
                            ConformanceTestHelper.AsObject(actualResp["error"])!,
                            ConformanceTestHelper.AsObject(inner.Value)!,
                            caseName);
                    }
                    else
                    {
                        AssertJsonEquals(inner.Value, actualResp[inner.Key], caseName);
                    }
                }
            }
            else
            {
                AssertJsonEquals(kv.Value, actualReply[kv.Key], caseName);
            }
        }
    }

    private static string[] ExpectedStringSet(JsonNode? node) =>
        (node as JsonArray ?? [])
        .Select(n => ConformanceTestHelper.AsString(n)!)
        .OrderBy(s => s, StringComparer.Ordinal)
        .ToArray();

    private static JsonNode? NormalizeTimestamps(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            var copy = new JsonObject();
            foreach (var kv in obj)
            {
                if (kv.Key == "timestamp" &&
                    kv.Value is JsonValue tv &&
                    tv.TryGetValue<string>(out var ts) &&
                    DateTimeOffset.TryParse(ts, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto))
                {
                    copy[kv.Key] = dto.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
                }
                else
                {
                    copy[kv.Key] = NormalizeTimestamps(kv.Value);
                }
            }

            return copy;
        }

        if (node is JsonArray arr)
        {
            return new JsonArray(arr.Select(NormalizeTimestamps).ToArray());
        }

        return node?.DeepClone();
    }

    private static void AssertJsonEquals(JsonNode? expected, JsonNode? actual, string caseName)
    {
        Assert.True(
            JsonNodeEqualityComparer.DeepEquals(expected, actual),
            $"{caseName}: JSON mismatch.\nExpected: {expected?.ToJsonString() ?? "null"}\nActual:   {actual?.ToJsonString() ?? "null"}");
    }

    private static class JsonNodeEqualityComparer
    {
        public static bool DeepEquals(JsonNode? a, JsonNode? b)
        {
            if (a is null && b is null)
            {
                return true;
            }

            if (a is null || b is null)
            {
                return false;
            }

            if (a is JsonObject oa && b is JsonObject ob)
            {
                if (oa.Count != ob.Count)
                {
                    return false;
                }

                foreach (var kv in oa)
                {
                    if (!ob.TryGetPropertyValue(kv.Key, out var valB) || !DeepEquals(kv.Value, valB))
                    {
                        return false;
                    }
                }

                return true;
            }

            if (a is JsonArray aa && b is JsonArray ab)
            {
                if (aa.Count != ab.Count)
                {
                    return false;
                }

                for (var i = 0; i < aa.Count; i++)
                {
                    if (!DeepEquals(aa[i], ab[i]))
                    {
                        return false;
                    }
                }

                return true;
            }

            if (a is JsonValue va && b is JsonValue vb)
            {
                var ka = va.GetValueKind();
                var kb = vb.GetValueKind();
                if (ka == JsonValueKind.Number && kb == JsonValueKind.Number)
                {
                    if (TryAsDecimal(va, out var ma) && TryAsDecimal(vb, out var mb))
                    {
                        return ma == mb;
                    }

                    if (TryAsDouble(va, out var da) && TryAsDouble(vb, out var db))
                    {
                        return BitConverter.DoubleToInt64Bits(da) == BitConverter.DoubleToInt64Bits(db);
                    }
                }

                return JsonNode.DeepEquals(a, b);
            }

            return JsonNode.DeepEquals(a, b);
        }

        private static bool TryAsDecimal(JsonValue v, out decimal value)
        {
            if (v.TryGetValue<decimal>(out value)) return true;
            if (v.TryGetValue<long>(out var l)) { value = l; return true; }
            if (v.TryGetValue<int>(out var i)) { value = i; return true; }
            if (v.TryGetValue<double>(out var d) && decimal.TryParse(d.ToString(CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out value)) return true;
            return decimal.TryParse(v.ToJsonString(), NumberStyles.Any, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryAsDouble(JsonValue v, out double value)
        {
            if (v.TryGetValue<double>(out value)) return true;
            if (v.TryGetValue<long>(out var l)) { value = l; return true; }
            if (v.TryGetValue<int>(out var i)) { value = i; return true; }
            return double.TryParse(v.ToJsonString(), NumberStyles.Any, CultureInfo.InvariantCulture, out value);
        }
    }
}
