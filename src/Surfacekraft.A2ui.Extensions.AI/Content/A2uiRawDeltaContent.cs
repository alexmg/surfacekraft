using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// Optional <see cref="AIContent"/> exposing raw model text deltas (including inside A2UI tags)
/// when <see cref="A2uiChatClientOptions.EmitRawTextDeltas"/> is enabled.
/// </summary>
public sealed class A2uiRawDeltaContent : AIContent
{
    /// <summary>Initializes a new <see cref="A2uiRawDeltaContent"/> wrapping a raw model text delta.</summary>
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

    /// <summary>Gets the raw text delta chunk emitted by the model.</summary>
    public string Delta { get; }

    /// <summary>Gets the active inference format for the attempt.</summary>
    public A2uiInferenceFormat Format { get; }

    /// <summary>Gets the target surface identifier.</summary>
    public string SurfaceId { get; }

    /// <summary>Gets the 1-based attempt number within the active format.</summary>
    public int Attempt { get; }

    /// <summary>Gets a value indicating whether this delta came from an Express-to-DirectJson fallback attempt.</summary>
    public bool IsFallback { get; }
}
