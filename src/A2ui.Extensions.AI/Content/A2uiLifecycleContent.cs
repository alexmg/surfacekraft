using Microsoft.Extensions.AI;

namespace A2ui.Extensions.AI;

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
