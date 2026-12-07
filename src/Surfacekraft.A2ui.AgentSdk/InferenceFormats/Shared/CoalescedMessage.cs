using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;

/// <summary>
/// A surface message after coalescing consecutive same-surface updates.
/// </summary>
/// <param name="Kind">The coalesced operation kind (<c>create</c>, <c>update</c>, <c>delete</c>, or <c>call</c>).</param>
/// <param name="SurfaceId">The target surface identifier, or an empty string for standalone function calls.</param>
/// <param name="CatalogId">The resolved catalog identifier for the surface, if known.</param>
/// <param name="SendDataModel">Optional flag from <c>createSurface</c> indicating whether the client should send its data model.</param>
/// <param name="Components">The component objects belonging to this surface operation.</param>
/// <param name="Data">The initial data model object for a <c>create</c> message.</param>
/// <param name="DataUpdates">Path-and-value pairs for <c>updateDataModel</c> operations coalesced into an <c>update</c> message.</param>
/// <param name="FunctionCallId">The function call identifier for a <c>call</c> message.</param>
/// <param name="CallFunction">The <c>callFunction</c> payload for a <c>call</c> message.</param>
/// <param name="Extensions">Surface-level metadata extensions from <c>createSurface</c>, if present.</param>
/// <param name="ComponentExtensions">Per-component metadata extensions keyed by component ID, if present.</param>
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
