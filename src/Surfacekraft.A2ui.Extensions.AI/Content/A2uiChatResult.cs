using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// Final structured summary produced by <see cref="A2uiChatClient"/> for a completed or failed A2UI turn.
/// </summary>
public sealed class A2uiChatResult
{
    /// <summary>Gets a value indicating whether A2UI compilation and validation succeeded.</summary>
    public bool Succeeded { get; init; }

    /// <summary>Gets the target surface identifier used for the turn.</summary>
    public string SurfaceId { get; init; } = string.Empty;

    /// <summary>Gets the inference format originally requested before any fallback.</summary>
    public A2uiInferenceFormat RequestedFormat { get; init; }

    /// <summary>Gets the inference format that produced the final result.</summary>
    public A2uiInferenceFormat Format { get; init; }

    /// <summary>Gets the compiled and post-processed A2UI protocol messages.</summary>
    public IReadOnlyList<JsonObject> Messages { get; init; } = [];

    /// <summary>Gets the raw model reply from the final attempt.</summary>
    public string RawReply { get; init; } = string.Empty;

    /// <summary>Gets the validation or compilation error message when <see cref="Succeeded"/> is <see langword="false"/>.</summary>
    public string? ErrorMessage { get; init; }

    /// <summary>Gets the total number of model attempts executed across primary and fallback formats.</summary>
    public int Attempts { get; init; }

    /// <summary>Gets the number of retry attempts performed.</summary>
    public int RetryCount { get; init; }

    /// <summary>Gets a value indicating whether Express-to-DirectJson fallback was used.</summary>
    public bool UsedFallback { get; init; }

    /// <summary>Gets the elapsed time in milliseconds to the first token, if observed.</summary>
    public long? FirstTokenMs { get; init; }

    /// <summary>Gets the total elapsed duration in milliseconds for the turn.</summary>
    public long TotalMs { get; init; }
}
