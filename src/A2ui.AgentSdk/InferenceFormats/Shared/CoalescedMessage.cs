using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.InferenceFormats.Shared;

/// <summary>
/// A surface message after coalescing consecutive same-surface updates.
/// </summary>
public sealed record CoalescedMessage(
    string Kind,
    string SurfaceId,
    string? CatalogId = null,
    bool? SendDataModel = null,
    List<JsonObject>? Components = null,
    JsonObject? Data = null,
    List<(string Path, JsonNode? Value)>? DataUpdates = null,
    string? FunctionCallId = null,
    JsonObject? CallFunction = null,
    JsonObject? Extensions = null,
    IReadOnlyDictionary<string, JsonObject>? ComponentExtensions = null);
