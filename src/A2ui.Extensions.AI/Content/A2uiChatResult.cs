using System.Text.Json.Nodes;

namespace A2ui.Extensions.AI;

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
