using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Rpc;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

public sealed class RendererFunctionCallsConformanceTests
{
    private const string Suite = "agent/renderer_function_calls.yaml";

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
    public async Task RendererFunctionCalls_Conformance(int index, string caseName)
    {
        var testCase = Cases.Value[index];
        Assert.Equal("call_renderer_function", ConformanceTestHelper.AsString(testCase["action"]));

        var args = ConformanceTestHelper.AsObject(testCase["args"]) ?? new JsonObject();
        List<A2uiCatalog>? catalogs = null;
        if (args["catalogs"] is JsonArray catArr)
        {
            catalogs = catArr.OfType<JsonObject>().Select(BuildCatalog).ToList();
        }

        TimeSpan? defaultTimeout = null;
        if (TryGetDouble(args["default_timeout_ms"], out var dtMs))
        {
            defaultTimeout = TimeSpan.FromMilliseconds(dtMs);
        }

        var maxPending = 100;
        if (TryGetInt(args["max_pending"], out var mp))
        {
            maxPending = mp;
        }

        JsonObject? lastSentMessage = null;

        RendererFunctionCalls CreateCalls() => new(
            send: (msg, _) =>
            {
                lastSentMessage = msg;
                return Task.CompletedTask;
            },
            catalogs: catalogs,
            defaultTimeout: defaultTimeout,
            maxPending: maxPending,
            enableRealTimeouts: false);

        if (testCase.TryGetPropertyValue("expect_error", out var buildErrNode) && buildErrNode is not null)
        {
            var ex = Assert.ThrowsAny<Exception>(CreateCalls);
            AssertBuildErrorMatches(ex, buildErrNode, caseName);
            return;
        }

        using var calls = CreateCalls();
        var processor = new RendererToAgentMessageProcessor(
            Array.Empty<A2uiCatalog>(),
            onAction: null,
            onError: null,
            onRendererFunctionResponse: calls.HandleResponse);

        var tasks = new Dictionary<string, Task<JsonNode?>>(StringComparer.Ordinal);
        var callIds = new Dictionary<string, string>(StringComparer.Ordinal);
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        var steps = (testCase["steps"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        for (var stepIdx = 0; stepIdx < steps.Count; stepIdx++)
        {
            var step = steps[stepIdx];
            var where = $"{caseName} step {stepIdx}";

            if (step["call"] is JsonObject callSpec)
            {
                var label = ConformanceTestHelper.AsString(callSpec["label"])!;
                var catalogId = ConformanceTestHelper.AsString(callSpec["catalogId"])!;
                var name = ConformanceTestHelper.AsString(callSpec["name"])!;
                var callArgs = callSpec.TryGetPropertyValue("args", out var aNode) ? aNode?.DeepClone() : null;
                var surfaceId = ConformanceTestHelper.AsString(callSpec["surfaceId"]);
                var callIdOverride = callSpec.ContainsKey("functionCallId")
                    ? (ConformanceTestHelper.AsString(callSpec["functionCallId"]) ?? string.Empty)
                    : null;
                TimeSpan? callTimeout = TryGetDouble(callSpec["timeout_ms"], out var tMs)
                    ? TimeSpan.FromMilliseconds(tMs)
                    : null;

                lastSentMessage = null;

                if (step.TryGetPropertyValue("expect_error", out var stepErrNode) && stepErrNode is not null)
                {
                    var callTask = calls.CallAsync(
                        name: name,
                        catalogId: catalogId,
                        args: callArgs,
                        timeout: callTimeout,
                        functionCallId: callIdOverride,
                        surfaceId: surfaceId);
                    await WaitForSettleAsync(callTask, $"{where}: expected immediate error, but call remained pending.");
                    var rpcErr = await Assert.ThrowsAsync<A2uiRpcError>(async () => await callTask);
                    AssertCallErrorMatches(rpcErr, stepErrNode, where);
                    Assert.Null(lastSentMessage);
                }
                else
                {
                    var task = calls.CallAsync(
                        name: name,
                        catalogId: catalogId,
                        args: callArgs,
                        timeout: callTimeout,
                        functionCallId: callIdOverride,
                        surfaceId: surfaceId);

                    Assert.NotNull(lastSentMessage);
                    var sentClone = (JsonObject)lastSentMessage!.DeepClone();
                    var body = ConformanceTestHelper.AsObject(sentClone["callRendererFunction"])!;
                    var generatedId = ConformanceTestHelper.AsString(body["functionCallId"]);
                    Assert.False(string.IsNullOrEmpty(generatedId), $"{where}: expected non-empty functionCallId.");
                    Assert.True(seenIds.Add(generatedId!), $"{where}: reused functionCallId '{generatedId}'.");
                    body.Remove("functionCallId");

                    callIds[label] = generatedId!;
                    tasks[label] = task;

                    if (step["expect_message"] is JsonObject expectMsg)
                    {
                        Assert.True(
                            JsonNode.DeepEquals(expectMsg, sentClone),
                            $"{where}: message mismatch.\nExpected: {expectMsg.ToJsonString()}\nActual:   {sentClone.ToJsonString()}");
                    }
                }
            }
            else if (step["respond"] is JsonObject respondSpec)
            {
                var targetCallId = respondSpec.ContainsKey("call")
                    ? callIds[ConformanceTestHelper.AsString(respondSpec["call"])!]
                    : ConformanceTestHelper.AsString(respondSpec["functionCallId"])!;

                var responseBody = new JsonObject { ["functionCallId"] = targetCallId };
                if (respondSpec["error"] is JsonObject errSpec)
                {
                    responseBody["error"] = errSpec.DeepClone();
                }
                else
                {
                    responseBody["value"] = respondSpec["value"]?.DeepClone();
                }

                var owned = calls.IsPending(targetCallId);
                var result = await processor.ProcessAsync(new JsonObject
                {
                    ["version"] = A2uiConstants.Version10,
                    ["rendererFunctionResponse"] = responseBody,
                });

                Assert.Equal(owned, result.Handled);
                Assert.Empty(result.Replies);
            }
            else if (TryGetDouble(step["advance_ms"], out var advMs))
            {
                calls.AdvanceVirtualTime(TimeSpan.FromMilliseconds(advMs));
            }
            else if (step["dispose"] is JsonObject disposeSpec)
            {
                var reason = disposeSpec["reason"] is JsonValue rVal && rVal.TryGetValue<string>(out var r)
                    ? r
                    : null;
                calls.Dispose(reason);
            }
            else
            {
                throw new InvalidOperationException($"{where}: unknown step {step.ToJsonString()}");
            }

            if (step["expect_calls"] is JsonObject expectCalls)
            {
                foreach (var kv in expectCalls)
                {
                    await AssertCallStateAsync(kv.Key, tasks[kv.Key], kv.Value, where);
                }
            }

            if (TryGetInt(step["expect_pending_count"], out var expectedPending))
            {
                Assert.Equal(expectedPending, calls.PendingCount);
            }
        }

        calls.Dispose();
        foreach (var task in tasks.Values)
        {
            _ = task.Exception;
        }
    }

    private static bool TryGetDouble(JsonNode? node, out double value)
    {
        if (node is JsonValue jv)
        {
            if (jv.TryGetValue<double>(out value)) return true;
            if (jv.TryGetValue<long>(out var l)) { value = l; return true; }
            if (jv.TryGetValue<int>(out var i)) { value = i; return true; }
        }

        value = 0;
        return false;
    }

    private static bool TryGetInt(JsonNode? node, out int value)
    {
        if (node is JsonValue jv)
        {
            if (jv.TryGetValue<int>(out value)) return true;
            if (jv.TryGetValue<long>(out var l) && l is >= int.MinValue and <= int.MaxValue)
            {
                value = (int)l;
                return true;
            }
        }

        value = 0;
        return false;
    }

    private static A2uiCatalog BuildCatalog(JsonObject entry)
    {
        var catalogId = ConformanceTestHelper.AsString(entry["catalogId"])!;
        var functionsObj = ConformanceTestHelper.AsObject(entry["functions"])!;
        var functions = new List<FunctionApi>();
        var argSchema = new JsonObject { ["type"] = "object" };

        foreach (var kv in functionsObj)
        {
            var spec = ConformanceTestHelper.AsObject(kv.Value) ?? new JsonObject();
            var allowedCallers = ConformanceTestHelper.AsString(spec["allowedCallers"]);
            var requiresUserActivation = spec.ContainsKey("requiresUserActivation") &&
                ConformanceTestHelper.AsBool(spec["requiresUserActivation"]);
            functions.Add(new FunctionApi(
                kv.Key,
                returnType: "any",
                schema: argSchema,
                allowedCallers: allowedCallers,
                requiresUserActivation: requiresUserActivation));
        }

        return A2uiCatalog.FromJson(new JsonObject
        {
            ["catalogId"] = catalogId,
            ["protocolVersion"] = "1.0",
        }).CopyWith(functions: functions);
    }

    private static void AssertBuildErrorMatches(Exception ex, JsonNode expectErrorNode, string caseName)
    {
        var obj = ConformanceTestHelper.AsObject(expectErrorNode)!;
        var unknown = obj.Select(kv => kv.Key).Where(k => k is not ("category" or "message")).ToList();
        Assert.True(unknown.Count == 0, $"{caseName}: Unhandled expect_error keys: {string.Join(", ", unknown)}");

        var category = ConformanceTestHelper.AsString(obj["category"]);
        Assert.Equal("CatalogError", category);
        Assert.IsAssignableFrom<A2uiCatalogError>(ex);

        if (obj["message"] is JsonValue mv && mv.TryGetValue<string>(out var expectedMsg))
        {
            Assert.Contains(expectedMsg, ex.Message, StringComparison.Ordinal);
        }
    }

    private static void AssertCallErrorMatches(A2uiRpcError ex, JsonNode expectErrorNode, string where)
    {
        var obj = ConformanceTestHelper.AsObject(expectErrorNode)!;
        var unknown = obj.Select(kv => kv.Key).Where(k => k is not ("code" or "message")).ToList();
        Assert.True(unknown.Count == 0, $"{where}: Unhandled expect_error keys: {string.Join(", ", unknown)}");

        Assert.Equal(ConformanceTestHelper.AsString(obj["code"]), ex.Code);
        if (obj["message"] is JsonValue mv && mv.TryGetValue<string>(out var expectedMsg))
        {
            Assert.Contains(expectedMsg, ex.Message, StringComparison.Ordinal);
        }
    }

    private static readonly TimeSpan SettleTimeout = TimeSpan.FromSeconds(5);

    private static async Task WaitForSettleAsync(Task task, string failureMessage)
    {
        if (task.IsCompleted)
        {
            return;
        }

        using var cts = new CancellationTokenSource(SettleTimeout);
        try
        {
            await task.WaitAsync(cts.Token);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested && !task.IsCanceled)
        {
            Assert.Fail(failureMessage);
        }
        catch when (task.IsCompleted)
        {
            // Faulted or externally canceled tasks have settled; callers inspect the outcome.
        }
    }

    private static async Task AssertCallStateAsync(string label, Task<JsonNode?> task, JsonNode? expected, string where)
    {
        if (expected is JsonValue ev && ev.TryGetValue<string>(out var str) && str == "pending")
        {
            await Task.Yield();
            Assert.False(task.IsCompleted, $"{where}: call '{label}' expected pending, but completed ({task.Status}).");
            return;
        }

        await WaitForSettleAsync(task, $"{where}: call '{label}' expected settled, but still pending.");
        Assert.True(task.IsCompleted, $"{where}: call '{label}' expected settled, but still pending.");
        var expObj = ConformanceTestHelper.AsObject(expected)!;

        if (expObj.ContainsKey("value"))
        {
            var actual = await task;
            Assert.True(
                JsonNode.DeepEquals(expObj["value"], actual),
                $"{where}: call '{label}' value mismatch. Expected: {expObj["value"]?.ToJsonString() ?? "null"}, Actual: {actual?.ToJsonString() ?? "null"}");
            return;
        }

        var expErr = ConformanceTestHelper.AsObject(expObj["error"])!;
        var rpcErr = await Assert.ThrowsAsync<A2uiRpcError>(async () => await task);
        Assert.False(string.IsNullOrEmpty(rpcErr.Message), $"{where}: call '{label}' expected non-empty error message.");
        Assert.Equal(ConformanceTestHelper.AsString(expErr["code"]), rpcErr.Code);
        if (expErr["message"] is JsonValue emv && emv.TryGetValue<string>(out var expMsg))
        {
            Assert.Contains(expMsg, rpcErr.Message, StringComparison.Ordinal);
        }
    }
}
