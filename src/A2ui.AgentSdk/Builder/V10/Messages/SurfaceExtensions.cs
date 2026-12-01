using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>
/// Helpers for attaching validated <c>metadata.extensions</c> to v1.0 <c>createSurface</c> messages
/// (matches upstream <c>set_surface_extensions</c>).
/// </summary>
public static class SurfaceExtensions
{
    /// <summary>
    /// Returns a new list of typed v1.0 message envelopes with <c>metadata.extensions</c> updated
    /// on matching <see cref="CreateSurfaceMessage"/> entries.
    /// </summary>
    public static List<BuilderBaseModel> SetSurfaceExtensions(
        IEnumerable<BuilderBaseModel> messages,
        IDictionary<string, JsonNode?>? extensions,
        string? surfaceId = null)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var validatedMeta = extensions is { Count: > 0 }
            ? new CreateSurfaceMetadata(extensions)
            : null;

        var result = new List<BuilderBaseModel>();
        foreach (var msg in messages)
        {
            if (msg is CreateSurfaceMessage csm &&
                (surfaceId is null || string.Equals(csm.CreateSurface.SurfaceId, surfaceId, StringComparison.Ordinal)))
            {
                result.Add(new CreateSurfaceMessage(csm.CreateSurface.CloneWithMetadata(validatedMeta), csm.Version));
            }
            else
            {
                result.Add(msg);
            }
        }

        return result;
    }

    /// <summary>
    /// Returns a new list of raw wire message <see cref="JsonObject"/>s with <c>metadata.extensions</c>
    /// updated on matching <c>createSurface</c> messages.
    /// </summary>
    public static List<JsonObject> SetSurfaceExtensions(
        IEnumerable<JsonObject> messages,
        IDictionary<string, JsonNode?>? extensions,
        string? surfaceId = null)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var validatedMeta = extensions is { Count: > 0 }
            ? new CreateSurfaceMetadata(extensions)
            : null;

        var result = new List<JsonObject>();
        foreach (var msg in messages)
        {
            if (msg["createSurface"] is JsonObject cs &&
                (surfaceId is null || string.Equals(cs["surfaceId"]?.GetValue<string>(), surfaceId, StringComparison.Ordinal)))
            {
                var copy = (JsonObject)msg.DeepClone();
                var csCopy = (JsonObject)copy["createSurface"]!;
                if (validatedMeta?.Extensions is { Count: > 0 })
                {
                    csCopy["metadata"] = new JsonObject
                    {
                        ["extensions"] = ComponentBuilderNode.ExtensionsToJsonObject(validatedMeta.Extensions),
                    };
                }
                else
                {
                    csCopy.Remove("metadata");
                }
                result.Add(copy);
            }
            else
            {
                result.Add((JsonObject)msg.DeepClone());
            }
        }

        return result;
    }
}
