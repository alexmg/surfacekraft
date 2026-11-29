using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace A2ui.Extensions.AI;

/// <summary>
/// <see cref="AIContent"/> carrying compiled A2UI protocol messages emitted progressively
/// from an <see cref="A2uiChatClient"/> stream.
/// </summary>
public sealed class A2uiMessagesContent : AIContent
{
    public A2uiMessagesContent(
        IReadOnlyList<JsonObject> messages,
        A2uiInferenceFormat format,
        string surfaceId,
        int attempt = 1,
        bool isFallback = false,
        IReadOnlyList<JsonObject>? rawMessages = null)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);

        Messages = messages;
        RawMessages = rawMessages ?? messages;
        Format = format;
        SurfaceId = surfaceId;
        Attempt = attempt;
        IsFallback = isFallback;
    }

    /// <summary>
    /// Compiled (and macro-expanded / post-processed, if configured) A2UI messages ready for transport.
    /// </summary>
    public IReadOnlyList<JsonObject> Messages { get; }

    /// <summary>
    /// Compiled A2UI messages before macro expansion or post-processing.
    /// </summary>
    public IReadOnlyList<JsonObject> RawMessages { get; }

    /// <summary>
    /// Inference format that produced these messages.
    /// </summary>
    public A2uiInferenceFormat Format { get; }

    /// <summary>
    /// Target surface identifier for this generation request.
    /// </summary>
    public string SurfaceId { get; }

    /// <summary>
    /// 1-based attempt number within the active format.
    /// </summary>
    public int Attempt { get; }

    /// <summary>
    /// Whether these messages were produced during an Express-to-DirectJson fallback attempt.
    /// </summary>
    public bool IsFallback { get; }
}

/// <summary>
/// Lifecycle stages emitted by <see cref="A2uiChatClient"/> via <see cref="A2uiLifecycleContent"/>.
/// </summary>
public enum A2uiLifecycleStage
{
    AttemptStarted,
    FirstToken,
    ValidationFailed,
    FallbackToDirectJson,
    Completed,
    Failed,
}

/// <summary>
/// <see cref="AIContent"/> signaling A2UI streaming, retry, fallback, and completion lifecycle milestones.
/// </summary>
public sealed class A2uiLifecycleContent : AIContent
{
    public A2uiLifecycleContent(
        A2uiLifecycleStage stage,
        A2uiInferenceFormat format,
        string surfaceId,
        int attempt,
        bool isFallback = false,
        string? errorMessage = null,
        bool willRetry = false,
        long? firstTokenMs = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);

        Stage = stage;
        Format = format;
        SurfaceId = surfaceId;
        Attempt = attempt;
        IsFallback = isFallback;
        ErrorMessage = errorMessage;
        WillRetry = willRetry;
        FirstTokenMs = firstTokenMs;
    }

    public A2uiLifecycleStage Stage { get; }
    public A2uiInferenceFormat Format { get; }
    public string SurfaceId { get; }
    public int Attempt { get; }
    public bool IsFallback { get; }
    public string? ErrorMessage { get; }
    public bool WillRetry { get; }
    public long? FirstTokenMs { get; }
}

/// <summary>
/// Optional <see cref="AIContent"/> exposing raw model text deltas (including inside A2UI tags)
/// when <see cref="A2uiChatClientOptions.EmitRawTextDeltas"/> is enabled.
/// </summary>
public sealed class A2uiRawDeltaContent : AIContent
{
    public A2uiRawDeltaContent(
        string delta,
        A2uiInferenceFormat format,
        string surfaceId,
        int attempt,
        bool isFallback = false)
    {
        ArgumentNullException.ThrowIfNull(delta);
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);

        Delta = delta;
        Format = format;
        SurfaceId = surfaceId;
        Attempt = attempt;
        IsFallback = isFallback;
    }

    public string Delta { get; }
    public A2uiInferenceFormat Format { get; }
    public string SurfaceId { get; }
    public int Attempt { get; }
    public bool IsFallback { get; }
}

/// <summary>
/// Final structured summary produced by <see cref="A2uiChatClient"/> for a completed or failed A2UI turn.
/// </summary>
public sealed class A2uiChatResult
{
    public bool Succeeded { get; init; }
    public string SurfaceId { get; init; } = string.Empty;
    public A2uiInferenceFormat RequestedFormat { get; init; }
    public A2uiInferenceFormat Format { get; init; }
    public IReadOnlyList<JsonObject> Messages { get; init; } = [];
    public string RawReply { get; init; } = string.Empty;
    public string? ErrorMessage { get; init; }
    public int Attempts { get; init; }
    public int RetryCount { get; init; }
    public bool UsedFallback { get; init; }
    public long? FirstTokenMs { get; init; }
    public long TotalMs { get; init; }
}

/// <summary>
/// <see cref="AIContent"/> carrying the final <see cref="A2uiChatResult"/> at the end of a streamed response.
/// </summary>
public sealed class A2uiResultContent : AIContent
{
    public A2uiResultContent(A2uiChatResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        Result = result;
    }

    public A2uiChatResult Result { get; }
}
