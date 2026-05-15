using System.Text.Json.Nodes;
using A2UI.AgentSdk.Core;

namespace A2UI.AgentSdk.A2A;

public sealed record A2uiDataPart(JsonNode Data, IReadOnlyDictionary<string, object> Metadata);
public sealed record A2uiAgentExtension(string Uri, string Description, IReadOnlyDictionary<string, object>? Params = null);

public static class A2uiA2a
{
    public const string A2uiExtensionBaseUri = "https://a2ui.org/a2a-extension/a2ui";
    public const string MimeTypeKey = "mimeType";
    public const string A2uiMimeType = "application/json+a2ui";

    public static A2uiDataPart CreateA2uiPart(JsonNode a2uiData) =>
        new(a2uiData.DeepClone(), new Dictionary<string, object> { [MimeTypeKey] = A2uiMimeType });

    public static bool IsA2uiPart(A2uiDataPart part) =>
        part.Metadata.TryGetValue(MimeTypeKey, out var value) &&
        value is string mime &&
        string.Equals(mime, A2uiMimeType, StringComparison.Ordinal);

    public static A2uiAgentExtension GetA2uiAgentExtension(
        A2uiVersion version,
        bool acceptsInlineCatalogs = false,
        IReadOnlyList<string>? supportedCatalogIds = null)
    {
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        if (acceptsInlineCatalogs)
        {
            parameters["acceptsInlineCatalogs"] = true;
        }

        if (supportedCatalogIds is { Count: > 0 })
        {
            parameters[A2uiConstants.SupportedCatalogIdsKey] = supportedCatalogIds;
        }

        return new A2uiAgentExtension(
            $"{A2uiExtensionBaseUri}/v{version.Value()}",
            "Provides agent driven UI using the A2UI JSON format.",
            parameters.Count > 0 ? parameters : null);
    }
}
