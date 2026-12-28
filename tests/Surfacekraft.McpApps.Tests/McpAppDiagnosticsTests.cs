using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Surfacekraft.Abstractions;
using Surfacekraft.McpApps.Hosting.AgUi;

namespace Surfacekraft.McpApps.Tests;

public sealed class McpAppDiagnosticsTests
{
    private sealed class RecordingObserver : IMcpAppBridgeObserver
    {
        public List<(string Method, string Decision)> Decisions { get; } = [];
        public List<string> ExecutedTools { get; } = [];

        public void OnBridgeDecision(
            string appId,
            string method,
            string serverId,
            string? toolOrResource,
            string decision,
            string? reason = null) => Decisions.Add((method, decision));

        public void OnToolCallExecuted(
            string appId,
            string serverId,
            string toolName,
            bool isError,
            TimeSpan elapsed) => ExecutedTools.Add(toolName);
    }

    private sealed class MinimalBackend(McpAppResourceSnapshot snapshot) : IMcpAppHostBackend
    {
        public Task<McpAppToolDescriptor?> FindToolAsync(string serverId, string toolName, CancellationToken cancellationToken = default) =>
            Task.FromResult<McpAppToolDescriptor?>(new McpAppToolDescriptor(serverId, "Demo", toolName, ReadOnlyHint: true));

        public Task<McpAppToolExecutionResult> CallToolAsync(string serverId, string toolName, JsonObject? arguments, CancellationToken cancellationToken = default) =>
            Task.FromResult(new McpAppToolExecutionResult(new JsonObject { ["ok"] = true }, IsError: false));

        public Task<McpAppResourceSnapshot?> ReadResourceAsync(string serverId, string resourceUri, CancellationToken cancellationToken = default) =>
            Task.FromResult<McpAppResourceSnapshot?>(snapshot);
    }

    private sealed class LockedCollection<T> : ICollection<T>
    {
        private readonly Lock _gate = new();
        private readonly List<T> _items = [];

        public int Count { get { lock (_gate) return _items.Count; } }
        public bool IsReadOnly => false;
        public void Add(T item) { lock (_gate) _items.Add(item); }
        public void Clear() { lock (_gate) _items.Clear(); }
        public bool Contains(T item) { lock (_gate) return _items.Contains(item); }
        public void CopyTo(T[] array, int arrayIndex) { lock (_gate) _items.CopyTo(array, arrayIndex); }
        public bool Remove(T item) { lock (_gate) return _items.Remove(item); }
        public List<T> Snapshot() { lock (_gate) return [.. _items]; }
        public IEnumerator<T> GetEnumerator() => Snapshot().GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [Fact]
    public async Task McpApps_EmitsOpenTelemetryActivitiesMetricsAndObserverCallbacks()
    {
        var activities = new LockedCollection<Activity>();
        var metrics = new LockedCollection<Metric>();
        var observer = new RecordingObserver();

        using var tracerProvider = Sdk.CreateTracerProviderBuilder()
            .SetSampler(new AlwaysOnSampler())
            .AddSource(SurfacekraftDiagnostics.McpAppsSourceName)
            .AddInMemoryExporter(activities)
            .Build();
        using var meterProvider = Sdk.CreateMeterProviderBuilder()
            .AddMeter(SurfacekraftDiagnostics.McpAppsSourceName)
            .AddInMemoryExporter(metrics)
            .Build();

        var snapshot = new McpAppResourceSnapshot(
            "ui://demo/app.html",
            "<!doctype html><html><body>Hi</body></html>",
            McpAppConstants.HtmlMimeType,
            McpAppResourceMetadata.Empty,
            McpAppCspBuilder.Build(McpAppResourceMetadata.Empty));
        var backend = new MinimalBackend(snapshot);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddMcpAppsHosting();
        builder.Services.AddSingleton<IMcpAppHostBackend>(backend);
        builder.Services.AddSingleton<IMcpAppBridgeObserver>(observer);

        var app = builder.Build();
        app.MapMcpAppHostEndpoints();
        await app.StartAsync();
        await using var _ = app;
        using var client = app.GetTestClient();

        var registry = app.Services.GetRequiredService<IMcpAppHostRegistry>();
        var options = app.Services.GetRequiredService<McpAppHostOptions>();
        var rawTool = AIFunctionFactory.Create(() => "ok", "ping");
        var wrapper = new McpAppToolWrapper(
            rawTool,
            "demo-srv",
            "Demo",
            "ping",
            new McpAppToolMetadata("ui://demo/app.html", []),
            (uri, ct) => backend.ReadResourceAsync("demo-srv", uri, ct),
            registry,
            options);

        string? launchedAppId = null;
        using (McpAppEventContext.BeginScope(content =>
        {
            if (content is McpAppLaunchContent launch)
            {
                launchedAppId = launch.Record.AppId;
            }
        }))
        {
            await wrapper.InvokeAsync();
        }

        launchedAppId.Should().NotBeNullOrWhiteSpace();

        var resp = await client.PostAsync(
            "/api/mcp-apps/tools/call",
            new StringContent(
                new JsonObject { ["appId"] = launchedAppId, ["toolName"] = "ping" }.ToJsonString(),
                Encoding.UTF8,
                "application/json"));
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        await resp.Content.ReadAsStringAsync();

        tracerProvider.ForceFlush();
        meterProvider.ForceFlush();

        activities.Snapshot().Should().Contain(a => a.Source.Name == McpAppDiagnostics.ActivitySourceName && a.OperationName == "mcp_apps.resource.load");
        activities.Snapshot().Should().Contain(a => a.Source.Name == McpAppDiagnostics.ActivitySourceName && a.OperationName == "mcp_apps.bridge.tools_call");

        var metricNames = metrics.Snapshot().Select(m => m.Name).ToList();
        metricNames.Should().Contain("mcp_apps.resource.load.duration");
        metricNames.Should().Contain("mcp_apps.resource.loads");
        metricNames.Should().Contain("mcp_apps.bridge.requests");

        observer.Decisions.Should().Contain((McpAppConstants.MethodToolsCall, "allow"));
        observer.ExecutedTools.Should().Contain("ping");
    }
}
