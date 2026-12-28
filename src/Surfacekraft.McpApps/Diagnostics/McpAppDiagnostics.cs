using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Logging;
using Surfacekraft.Abstractions;

namespace Surfacekraft.McpApps;

/// <summary>
/// OpenTelemetry-compatible <see cref="System.Diagnostics.ActivitySource"/>,
/// <see cref="System.Diagnostics.Metrics.Meter"/>, and structured logging helpers for
/// <c>Surfacekraft.McpApps</c> and <c>Surfacekraft.McpApps.Hosting.AgUi</c>.
/// </summary>
public static partial class McpAppDiagnostics
{
    /// <summary>The <see cref="System.Diagnostics.ActivitySource"/> name emitted by MCP Apps.</summary>
    public const string ActivitySourceName = SurfacekraftDiagnostics.McpAppsSourceName;

    /// <summary>The <see cref="System.Diagnostics.Metrics.Meter"/> name emitted by MCP Apps.</summary>
    public const string MeterName = SurfacekraftDiagnostics.McpAppsSourceName;

    private static readonly string InstrumentVersion =
        typeof(McpAppDiagnostics).Assembly.GetName().Version?.ToString() ?? "1.0.0";

    internal static readonly ActivitySource ActivitySource = new(ActivitySourceName, InstrumentVersion);
    internal static readonly Meter Meter = new(MeterName, InstrumentVersion);

    internal static readonly Histogram<double> ResourceLoadDurationMs = Meter.CreateHistogram<double>(
        name: "mcp_apps.resource.load.duration",
        unit: "ms",
        description: "Duration of MCP App ui:// resource loading and validation.");

    internal static readonly Counter<long> ResourceLoads = Meter.CreateCounter<long>(
        name: "mcp_apps.resource.loads",
        unit: "{load}",
        description: "Number of MCP App ui:// resource loads by cache state, delivery mode, and outcome.");

    internal static readonly Counter<long> ValidationIssues = Meter.CreateCounter<long>(
        name: "mcp_apps.validation.issues",
        unit: "{issue}",
        description: "Number of MCP Apps validation and CSP/permission sanitization findings.");

    internal static readonly Counter<long> BridgeRequests = Meter.CreateCounter<long>(
        name: "mcp_apps.bridge.requests",
        unit: "{request}",
        description: "Number of mediated MCP App host bridge requests by method, decision, server, and tool.");

    internal static void RecordResourceLoad(
        string serverId,
        string toolName,
        bool cacheHit,
        bool inlineDelivery,
        bool succeeded,
        double elapsedMs)
    {
        var tags = new TagList
        {
            { "mcp_apps.server", serverId },
            { "mcp_apps.tool", toolName },
            { "mcp_apps.cache", cacheHit ? "hit" : "miss" },
            { "mcp_apps.delivery", inlineDelivery ? "inline" : "lazy" },
            { "mcp_apps.outcome", succeeded ? "ok" : "error" },
        };
        ResourceLoadDurationMs.Record(elapsedMs, tags);
        ResourceLoads.Add(1, tags);
    }

    internal static void RecordValidationIssues(IReadOnlyList<McpAppValidationIssue> issues)
    {
        foreach (var issue in issues)
        {
            ValidationIssues.Add(1, new TagList
            {
                { "mcp_apps.issue.code", issue.Code },
                { "mcp_apps.issue.severity", issue.Severity == McpAppValidationSeverity.Error ? "error" : "warning" },
            });
        }
    }

    internal static void RecordBridgeRequest(
        string method,
        string decision,
        string serverId,
        string? toolName = null)
    {
        var tags = new TagList
        {
            { "mcp_apps.method", method },
            { "mcp_apps.decision", decision },
            { "mcp_apps.server", serverId },
        };
        if (!string.IsNullOrWhiteSpace(toolName))
        {
            tags.Add("mcp_apps.tool", toolName);
        }

        BridgeRequests.Add(1, tags);
    }

    [LoggerMessage(
        EventId = 4001,
        Level = LogLevel.Warning,
        Message = "Skipping MCP App launch for tool {ToolName} ({ResourceUri}) due to validation error(s): {Errors}")]
    internal static partial void ResourceValidationFailed(ILogger logger, string toolName, string resourceUri, string errors);

    [LoggerMessage(
        EventId = 4002,
        Level = LogLevel.Warning,
        Message = "Failed to load MCP App resource '{ResourceUri}' for tool '{ToolName}'; falling back to standard tool result.")]
    internal static partial void ResourceLoadFailed(ILogger logger, Exception exception, string resourceUri, string toolName);
}
