using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// <see cref="AIContent"/> carrying compiled A2UI protocol messages emitted progressively
/// from an <see cref="A2uiChatClient"/> stream.
/// </summary>
public sealed class A2uiMessagesContent : AIContent
{
    /// <summary>Initializes a new <see cref="A2uiMessagesContent"/> wrapping compiled A2UI messages.</summary>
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
