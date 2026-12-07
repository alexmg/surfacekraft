using System.Diagnostics;
using System.Diagnostics.Metrics;
using Surfacekraft.A2ui.AgentSdk.Diagnostics;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Microsoft.Extensions.Logging;

namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// OpenTelemetry-compatible <see cref="ActivitySource"/>, <see cref="Meter"/>, and structured
/// logging helpers for <see cref="A2uiChatClient"/>, emitting under <see cref="A2uiDiagnostics.ActivitySourceName"/>
/// and <see cref="A2uiDiagnostics.MeterName"/>.
/// </summary>
internal static partial class A2uiChatDiagnostics
{
    private static readonly string InstrumentVersion =
        typeof(A2uiChatDiagnostics).Assembly.GetName().Version?.ToString() ?? "1.0.0";

    internal static readonly ActivitySource ActivitySource =
        new(A2uiDiagnostics.ActivitySourceName, InstrumentVersion);

    internal static readonly Meter Meter =
        new(A2uiDiagnostics.MeterName, InstrumentVersion);

    internal static readonly Histogram<double> ChatDurationMs = Meter.CreateHistogram<double>(
        name: "a2ui.chat.duration",
        unit: "ms",
        description: "Total duration of an A2UI chat client execution including retries and fallback.");

    internal static readonly Counter<long> ChatRequests = Meter.CreateCounter<long>(
        name: "a2ui.chat.requests",
        unit: "{request}",
        description: "Number of A2UI chat client requests by format, fallback usage, and outcome.");

    internal static readonly Counter<long> ChatRetries = Meter.CreateCounter<long>(
        name: "a2ui.chat.retries",
        unit: "{retry}",
        description: "Number of A2UI compile/validation retries triggered by A2uiChatClient.");

    internal static readonly Counter<long> ChatFallbacks = Meter.CreateCounter<long>(
        name: "a2ui.chat.fallbacks",
        unit: "{fallback}",
        description: "Number of Express-to-DirectJson fallbacks triggered by A2uiChatClient.");

    internal static void RecordError(Activity? activity, string errorMessage, Exception? exception = null)
    {
        if (activity is null)
        {
            return;
        }

        activity.SetStatus(ActivityStatusCode.Error, errorMessage);
        if (exception is not null)
        {
            activity.SetTag("a2ui.error.type", exception.GetType().Name);
            activity.SetTag("a2ui.error.code", exception is A2uiError a2uiErr && !string.IsNullOrWhiteSpace(a2uiErr.Code)
                ? a2uiErr.Code
                : exception.GetType().Name);
        }
    }

    [LoggerMessage(
        EventId = 2001,
        Level = LogLevel.Debug,
        Message = "Starting A2UI chat execution: surface={SurfaceId}, format={Format}, maxRetries={MaxRetries}, fallback={FallbackEnabled}")]
    public static partial void ChatStarted(
        ILogger logger,
        string surfaceId,
        string format,
        int maxRetries,
        bool fallbackEnabled);

    [LoggerMessage(
        EventId = 2002,
        Level = LogLevel.Warning,
        Message = "A2UI {Format} attempt {Attempt} failed for surface {SurfaceId}; retrying: {ErrorMessage}")]
    public static partial void ChatRetrying(
        ILogger logger,
        string format,
        int attempt,
        string surfaceId,
        string errorMessage);

    [LoggerMessage(
        EventId = 2003,
        Level = LogLevel.Warning,
        Message = "A2UI Express exhausted retries for surface {SurfaceId}; falling back to DirectJson: {ErrorMessage}")]
    public static partial void ChatFallingBack(
        ILogger logger,
        string surfaceId,
        string errorMessage);

    [LoggerMessage(
        EventId = 2004,
        Level = LogLevel.Information,
        Message = "Completed A2UI chat execution: surface={SurfaceId}, format={Format}, attempts={Attempts}, fallback={UsedFallback}, messages={MessageCount}, elapsedMs={ElapsedMs:F1}")]
    public static partial void ChatCompleted(
        ILogger logger,
        string surfaceId,
        string format,
        int attempts,
        bool usedFallback,
        int messageCount,
        double elapsedMs);

    [LoggerMessage(
        EventId = 2005,
        Level = LogLevel.Warning,
        Message = "Failed A2UI chat execution: surface={SurfaceId}, format={Format}, attempts={Attempts}, fallback={UsedFallback}, error={ErrorMessage}")]
    public static partial void ChatFailed(
        ILogger logger,
        string surfaceId,
        string format,
        int attempts,
        bool usedFallback,
        string errorMessage);

    [LoggerMessage(
        EventId = 2006,
        Level = LogLevel.Information,
        Message = "Cancelled A2UI chat execution: surface={SurfaceId}, format={Format}, attempts={Attempts}")]
    public static partial void ChatCancelled(
        ILogger logger,
        string surfaceId,
        string format,
        int attempts);

    [LoggerMessage(
        EventId = 2007,
        Level = LogLevel.Warning,
        Message = "Inner IChatClient streaming error during A2UI {Format} attempt {Attempt} for surface {SurfaceId}")]
    public static partial void InnerStreamError(
        ILogger logger,
        Exception exception,
        string format,
        int attempt,
        string surfaceId);
}
