using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.A2a;

/// <summary>
/// Helpers for negotiating the Open Intelligent UI A2A extension and wrapping widget payloads in A2A data parts.
/// </summary>
public static class IntelligentUiA2a
{
    /// <summary>Canonical A2A extension URI advertising Open Intelligent UI widget support.</summary>
    public const string ExtensionUri = "https://surfacekraft.dev/a2a-extension/intelligent-ui/v1";

    /// <summary>Canonical MIME type (<c>application/open-intelligent-ui+json</c>) for Intelligent UI A2A data parts.</summary>
    public const string MimeType = "application/open-intelligent-ui+json";

    /// <summary>Metadata dictionary key storing an optional widget identifier.</summary>
    public const string WidgetIdKey = "widgetId";

    /// <summary>Creates an <see cref="IntelligentUiDataPart"/> wrapping a deep clone of <paramref name="payload"/>.</summary>
    public static IntelligentUiDataPart CreatePart(JsonNode payload, string? widgetId = null)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var metadata = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [A2uiA2a.MimeTypeKey] = MimeType,
        };
        if (!string.IsNullOrWhiteSpace(widgetId))
        {
            metadata[WidgetIdKey] = widgetId.Trim();
        }

        return new IntelligentUiDataPart(payload.DeepClone(), metadata);
    }

    /// <summary>Returns <see langword="true"/> when <paramref name="part"/> carries the Open Intelligent UI MIME type.</summary>
    public static bool IsIntelligentUiPart(IntelligentUiDataPart? part) =>
        part is not null &&
        part.Metadata.TryGetValue(A2uiA2a.MimeTypeKey, out var value) &&
        value is string mime &&
        string.Equals(mime, MimeType, StringComparison.Ordinal);

    /// <summary>Returns <see langword="true"/> when a generic <see cref="A2uiDataPart"/> carries the Open Intelligent UI MIME type.</summary>
    public static bool IsIntelligentUiPart(A2uiDataPart? part) =>
        part is not null &&
        part.Metadata.TryGetValue(A2uiA2a.MimeTypeKey, out var value) &&
        value is string mime &&
        string.Equals(mime, MimeType, StringComparison.Ordinal);

    /// <summary>Builds an <see cref="A2uiAgentExtension"/> descriptor for an A2A AgentCard advertising Open Intelligent UI.</summary>
    public static A2uiAgentExtension GetAgentExtension(IReadOnlyList<string>? hostFunctionNames = null)
    {
        Dictionary<string, object>? parameters = null;
        if (hostFunctionNames is { Count: > 0 })
        {
            parameters = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["hostFunctions"] = hostFunctionNames,
            };
        }

        return new A2uiAgentExtension(
            ExtensionUri,
            "Provides interactive sandboxed Open Intelligent UI widgets.",
            parameters);
    }

    /// <summary>Returns <see langword="true"/> if <paramref name="requestedUris"/> contains <see cref="ExtensionUri"/>.</summary>
    public static bool TryActivate(IReadOnlyList<string> requestedUris)
    {
        ArgumentNullException.ThrowIfNull(requestedUris);
        return requestedUris.Any(static uri => string.Equals(uri, ExtensionUri, StringComparison.Ordinal));
    }
}
