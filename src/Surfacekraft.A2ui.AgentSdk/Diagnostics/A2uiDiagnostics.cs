using System.Diagnostics;
using System.Diagnostics.Metrics;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Diagnostics;

/// <summary>
/// OpenTelemetry-compatible <see cref="System.Diagnostics.ActivitySource"/> and
/// <see cref="System.Diagnostics.Metrics.Meter"/> diagnostics for <c>Surfacekraft.A2ui.AgentSdk</c>.
/// </summary>
/// <remarks>
/// Subscribe with OpenTelemetry via <c>.AddSource(A2uiDiagnostics.ActivitySourceName)</c>
/// and <c>.AddMeter(A2uiDiagnostics.MeterName)</c>. When no listener is registered,
/// tracing and metrics incur near-zero overhead.
/// </remarks>
public static class A2uiDiagnostics
{
    /// <summary>The <see cref="System.Diagnostics.ActivitySource"/> name emitted by <c>Surfacekraft.A2ui.AgentSdk</c>.</summary>
    public const string ActivitySourceName = "Surfacekraft.A2ui.AgentSdk";

    /// <summary>The <see cref="System.Diagnostics.Metrics.Meter"/> name emitted by <c>Surfacekraft.A2ui.AgentSdk</c>.</summary>
    public const string MeterName = "Surfacekraft.A2ui.AgentSdk";

    private static readonly string InstrumentVersion =
        typeof(A2uiDiagnostics).Assembly.GetName().Version?.ToString() ?? "1.0.0";

    internal static readonly ActivitySource ActivitySource = new(ActivitySourceName, InstrumentVersion);
    internal static readonly Meter Meter = new(MeterName, InstrumentVersion);

    internal static readonly Histogram<double> ParseDurationMs = Meter.CreateHistogram<double>(
        name: "a2ui.parse.duration",
        unit: "ms",
        description: "Duration of A2UI response parsing and compilation.");

    internal static readonly Counter<long> ParseRequests = Meter.CreateCounter<long>(
        name: "a2ui.parse.requests",
        unit: "{request}",
        description: "Number of A2UI response parse operations by format, version, and result.");

    internal static readonly Histogram<double> StreamDurationMs = Meter.CreateHistogram<double>(
        name: "a2ui.stream.duration",
        unit: "ms",
        description: "Total duration of an A2UI streaming parse session from open to close.");

    internal static readonly Counter<long> StreamMessages = Meter.CreateCounter<long>(
        name: "a2ui.stream.messages",
        unit: "{message}",
        description: "Number of compiled A2UI messages emitted during streaming.");

    internal static readonly Counter<long> StreamRejectedBlocks = Meter.CreateCounter<long>(
        name: "a2ui.stream.rejected_blocks",
        unit: "{block}",
        description: "Number of A2UI blocks rejected during streaming.");

    internal static readonly Histogram<double> DecompileDurationMs = Meter.CreateHistogram<double>(
        name: "a2ui.decompile.duration",
        unit: "ms",
        description: "Duration of A2UI JSON to Express decompilation.");

    internal static readonly Counter<long> DecompileRequests = Meter.CreateCounter<long>(
        name: "a2ui.decompile.requests",
        unit: "{request}",
        description: "Number of A2UI Express decompilation operations by version and result.");

    internal static readonly Histogram<double> MacroExpandDurationMs = Meter.CreateHistogram<double>(
        name: "a2ui.macro.duration",
        unit: "ms",
        description: "Duration of A2UI macro expansion passes.");

    internal static readonly Counter<long> MacroExpansions = Meter.CreateCounter<long>(
        name: "a2ui.macro.expansions",
        unit: "{expansion}",
        description: "Number of A2UI macro component expansions by macro name and result.");

    internal static string GetFormatName(InferenceFormat format) =>
        format switch
        {
            ExpressFormat => "express",
            DirectJsonFormat => "direct_json",
            _ => format.GetType().Name,
        };

    internal static string GetPrimaryCatalogId(IReadOnlyList<A2uiCatalog> catalogs) =>
        catalogs.Count > 0 ? catalogs[0].CatalogId : "unknown";

    internal static string GetPrimaryVersion(IReadOnlyList<A2uiCatalog> catalogs) =>
        catalogs.Count > 0 ? catalogs[0].Version.WireValue() : "unknown";

    internal static string GetErrorCode(Exception exception)
    {
        if (exception is A2uiError a2uiError && !string.IsNullOrWhiteSpace(a2uiError.Code))
        {
            return a2uiError.Code;
        }

        return exception.GetType().Name;
    }

    internal static void RecordError(Activity? activity, Exception exception)
    {
        if (activity is null)
        {
            return;
        }

        activity.SetStatus(ActivityStatusCode.Error, exception.Message);
        activity.SetTag("a2ui.error.type", exception.GetType().Name);
        activity.SetTag("a2ui.error.code", GetErrorCode(exception));
    }
}
