using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Logging;
using Surfacekraft.Abstractions;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// OpenTelemetry-compatible <see cref="System.Diagnostics.ActivitySource"/>,
/// <see cref="System.Diagnostics.Metrics.Meter"/>, and structured logging helpers for
/// <c>Surfacekraft.IntelligentUi</c> and <c>Surfacekraft.IntelligentUi.Hosting.AgUi</c>.
/// </summary>
public static partial class IntelligentUiDiagnostics
{
    /// <summary>The <see cref="System.Diagnostics.ActivitySource"/> name emitted by Intelligent UI.</summary>
    public const string ActivitySourceName = SurfacekraftDiagnostics.IntelligentUiSourceName;

    /// <summary>The <see cref="System.Diagnostics.Metrics.Meter"/> name emitted by Intelligent UI.</summary>
    public const string MeterName = SurfacekraftDiagnostics.IntelligentUiSourceName;

    private static readonly string InstrumentVersion =
        typeof(IntelligentUiDiagnostics).Assembly.GetName().Version?.ToString() ?? "1.0.0";

    internal static readonly ActivitySource ActivitySource = new(ActivitySourceName, InstrumentVersion);
    internal static readonly Meter Meter = new(MeterName, InstrumentVersion);

    internal static readonly Histogram<double> RoutingDurationMs = Meter.CreateHistogram<double>(
        name: "intelligent_ui.routing.duration",
        unit: "ms",
        description: "Duration of Intelligent UI presentation routing decisions.");

    internal static readonly Counter<long> RoutingDecisions = Meter.CreateCounter<long>(
        name: "intelligent_ui.routing.decisions",
        unit: "{decision}",
        description: "Number of Intelligent UI presentation routing decisions by mode, visualization, and source.");

    internal static readonly Histogram<double> WidgetDurationMs = Meter.CreateHistogram<double>(
        name: "intelligent_ui.widget.duration",
        unit: "ms",
        description: "Total duration of an Intelligent UI generateSandboxedUi execution.");

    internal static readonly Counter<long> WidgetGenerations = Meter.CreateCounter<long>(
        name: "intelligent_ui.widget.generations",
        unit: "{generation}",
        description: "Number of Intelligent UI widget generations by transport mode (streamed/buffered) and outcome.");

    internal static readonly Counter<long> ValidationIssues = Meter.CreateCounter<long>(
        name: "intelligent_ui.validation.issues",
        unit: "{issue}",
        description: "Number of static guardrail findings emitted by IntelligentUiValidator.");

    internal static readonly Counter<long> WidgetRetries = Meter.CreateCounter<long>(
        name: "intelligent_ui.widget.retries",
        unit: "{retry}",
        description: "Number of Intelligent UI validation retries triggered.");

    internal static void RecordRoutingDecision(PresentationDecision decision, double elapsedMs)
    {
        var tags = new TagList
        {
            { "intelligent_ui.mode", decision.ModeWireName },
            { "intelligent_ui.visualization", decision.VisualizationKind },
            { "intelligent_ui.source", decision.Source },
        };
        RoutingDurationMs.Record(elapsedMs, tags);
        RoutingDecisions.Add(1, tags);
    }

    internal static void RecordWidgetGeneration(bool wasStreamed, bool succeeded, double elapsedMs)
    {
        var tags = new TagList
        {
            { "intelligent_ui.transport", wasStreamed ? "streamed" : "buffered" },
            { "intelligent_ui.outcome", succeeded ? "ok" : "error" },
        };
        WidgetDurationMs.Record(elapsedMs, tags);
        WidgetGenerations.Add(1, tags);
    }

    internal static void RecordValidationIssues(IReadOnlyList<IntelligentUiValidationIssue> issues)
    {
        foreach (var issue in issues)
        {
            ValidationIssues.Add(1, new TagList
            {
                { "intelligent_ui.issue.code", issue.Code },
                { "intelligent_ui.issue.severity", issue.Severity == IntelligentUiValidationSeverity.Error ? "error" : "warning" },
            });
        }
    }

    [LoggerMessage(
        EventId = 3001,
        Level = LogLevel.Warning,
        Message = "Intelligent UI validation error on call {CallId} ({Code}): {Message}")]
    internal static partial void ValidationError(ILogger logger, string callId, string code, string message);

    [LoggerMessage(
        EventId = 3002,
        Level = LogLevel.Debug,
        Message = "Intelligent UI validation warning on call {CallId} ({Code}): {Message}")]
    internal static partial void ValidationWarning(ILogger logger, string callId, string code, string message);

    [LoggerMessage(
        EventId = 3003,
        Level = LogLevel.Warning,
        Message = "Open Intelligent UI buffered validation failed on attempt {Attempt}; retrying: {Reason}")]
    internal static partial void ValidationRetrying(ILogger logger, int attempt, string reason);
}
