using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Rpc;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Rpc;

public sealed class RendererFunctionCallsTests
{
    private const string TestCatalogId = "test/agent_functions";

    [Fact]
    public async Task PublicConstructor_RealTimeoutEnabled_TimesOutPendingCall()
    {
        using var calls = new RendererFunctionCalls(
            send: _ => { },
            defaultTimeout: TimeSpan.FromMilliseconds(40));

        var callTask = calls.CallAsync("getLocale", TestCatalogId);

        var error = await Assert.ThrowsAsync<A2uiRpcError>(async () =>
            await callTask.WaitAsync(TimeSpan.FromSeconds(5)));

        Assert.Equal(RpcErrorCodes.Timeout, error.Code);
        Assert.Equal(0, calls.PendingCount);
    }

    [Fact]
    public async Task VirtualClockMode_RealTimeoutDisabled_RemainsPendingUntilAdvanceVirtualTime()
    {
        using var calls = new RendererFunctionCalls(
            send: (_, _) => Task.CompletedTask,
            catalogs: null,
            defaultTimeout: TimeSpan.FromMilliseconds(20),
            maxPending: 100,
            enableRealTimeouts: false);

        var callTask = calls.CallAsync("getLocale", TestCatalogId, functionCallId: "virtual-1");

        await Task.Delay(60);
        Assert.False(callTask.IsCompleted);
        Assert.Equal(1, calls.PendingCount);

        calls.AdvanceVirtualTime(TimeSpan.FromMilliseconds(20));

        var error = await Assert.ThrowsAsync<A2uiRpcError>(async () =>
            await callTask.WaitAsync(TimeSpan.FromSeconds(5)));

        Assert.Equal(RpcErrorCodes.Timeout, error.Code);
        Assert.Equal("virtual-1", error.FunctionCallId);
        Assert.Equal(0, calls.PendingCount);
    }

    [Fact]
    public async Task HandleResponse_SettlesValueAndErrorReliably()
    {
        var sentIds = new List<string>();
        using var calls = new RendererFunctionCalls(
            send: (msg, _) =>
            {
                var body = msg["callRendererFunction"]!.AsObject();
                sentIds.Add(body["functionCallId"]!.GetValue<string>());
                return Task.CompletedTask;
            },
            catalogs: null,
            defaultTimeout: TimeSpan.FromSeconds(30),
            maxPending: 100,
            enableRealTimeouts: false);

        var successTask = calls.CallAsync("getLocale", TestCatalogId, functionCallId: "ok-call");
        var errorTask = calls.CallAsync("getLocation", TestCatalogId, functionCallId: "err-call");

        Assert.Equal(["ok-call", "err-call"], sentIds);
        Assert.Equal(2, calls.PendingCount);

        Assert.True(calls.HandleResponse(new JsonObject
        {
            ["version"] = A2uiConstants.Version10,
            ["rendererFunctionResponse"] = new JsonObject
            {
                ["functionCallId"] = "ok-call",
                ["value"] = "en-AU",
            },
        }));

        Assert.True(calls.HandleResponse(new JsonObject
        {
            ["version"] = A2uiConstants.Version10,
            ["rendererFunctionResponse"] = new JsonObject
            {
                ["functionCallId"] = "err-call",
                ["error"] = new JsonObject
                {
                    ["code"] = "PERMISSION_DENIED",
                    ["message"] = "The user declined.",
                },
            },
        }));

        var value = await successTask.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("en-AU", value?.GetValue<string>());

        var rpcError = await Assert.ThrowsAsync<A2uiRpcError>(async () =>
            await errorTask.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal("PERMISSION_DENIED", rpcError.Code);
        Assert.Equal("The user declined.", rpcError.Message);
        Assert.Equal(0, calls.PendingCount);
    }

    [Fact]
    public async Task CallAsync_InvalidFunctionName_FaultsSynchronouslyBeforeSending()
    {
        var sendCount = 0;
        using var calls = new RendererFunctionCalls(
            send: (_, _) =>
            {
                sendCount++;
                return Task.CompletedTask;
            },
            catalogs: null,
            defaultTimeout: TimeSpan.FromSeconds(30),
            maxPending: 100,
            enableRealTimeouts: false);

        var callTask = calls.CallAsync(string.Empty, TestCatalogId);

        Assert.True(callTask.IsFaulted);
        Assert.Equal(0, sendCount);
        Assert.Equal(0, calls.PendingCount);

        var error = await Assert.ThrowsAsync<A2uiRpcError>(async () => await callTask);
        Assert.Equal(RpcErrorCodes.InvalidFunctionCall, error.Code);
    }
}
