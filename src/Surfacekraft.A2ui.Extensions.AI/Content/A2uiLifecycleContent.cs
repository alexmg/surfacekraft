using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// <see cref="AIContent"/> signaling A2UI streaming, retry, fallback, and completion lifecycle milestones.
/// </summary>
public sealed class A2uiLifecycleContent : AIContent
{
    /// <summary>Initializes a new <see cref="A2uiLifecycleContent"/> describing a lifecycle milestone.</summary>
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

    /// <summary>Gets the lifecycle stage represented by this milestone.</summary>
    public A2uiLifecycleStage Stage { get; }

    /// <summary>Gets the active inference format for the attempt.</summary>
    public A2uiInferenceFormat Format { get; }

    /// <summary>Gets the target surface identifier.</summary>
    public string SurfaceId { get; }

    /// <summary>Gets the 1-based attempt number within the active format.</summary>
    public int Attempt { get; }

    /// <summary>Gets a value indicating whether this milestone belongs to an Express-to-DirectJson fallback attempt.</summary>
    public bool IsFallback { get; }

    /// <summary>Gets the error message associated with a failure milestone, if any.</summary>
    public string? ErrorMessage { get; }

    /// <summary>Gets a value indicating whether another attempt will follow after a validation failure.</summary>
    public bool WillRetry { get; }

    /// <summary>Gets the elapsed milliseconds to the first token, if applicable.</summary>
    public long? FirstTokenMs { get; }
}
