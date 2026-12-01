using Microsoft.Extensions.AI;

namespace A2ui.Extensions.AI;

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
