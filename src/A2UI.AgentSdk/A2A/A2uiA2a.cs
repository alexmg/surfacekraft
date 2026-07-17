using System.Text.Json.Nodes;
using A2UI.AgentSdk.Core;

namespace A2UI.AgentSdk.A2A;

public sealed record A2uiDataPart(JsonNode Data, IReadOnlyDictionary<string, object> Metadata);
public sealed record A2uiAgentExtension(string Uri, string Description, IReadOnlyDictionary<string, object>? Params = null);

public static class A2uiA2a
{
    public const string A2uiExtensionBaseUri = "https://a2ui.org/a2a-extension/a2ui";
    public const string MimeTypeKey = "mimeType";
    public const string A2uiMimeType = "application/a2ui+json";
    public const string LegacyA2uiMimeType = "application/json+a2ui";

    public static A2uiDataPart CreateA2uiPart(JsonNode a2uiData, A2uiVersion? version = null)
    {
        var mimeType = version is null or A2uiVersion.V08 or A2uiVersion.V09
            ? LegacyA2uiMimeType
            : A2uiMimeType;
        return new A2uiDataPart(a2uiData.DeepClone(), new Dictionary<string, object> { [MimeTypeKey] = mimeType });
    }

    public static bool IsA2uiPart(A2uiDataPart part) =>
        part.Metadata.TryGetValue(MimeTypeKey, out var value) &&
        value is string mime &&
        (string.Equals(mime, A2uiMimeType, StringComparison.Ordinal) ||
         string.Equals(mime, LegacyA2uiMimeType, StringComparison.Ordinal));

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

    public static bool TryActivateExtension(IReadOnlyList<string> uris)
    {
        ArgumentNullException.ThrowIfNull(uris);
        return uris.Any(uri => TryExtractExtensionVersion(uri, out _));
    }

    public static (string? Activated, A2uiVersion? Version) TryActivate(
        IReadOnlyList<string> requested,
        IReadOnlyList<string> advertised)
    {
        var (activated, versionString) = TryActivateVersion(requested, advertised);
        if (activated is null)
        {
            return (null, null);
        }

        if (string.IsNullOrWhiteSpace(versionString) || !TryMapKnownVersion(versionString, out var version))
        {
            // Preserve activation even if the version is newer than this SDK enum knows about.
            return (activated, null);
        }

        return (activated, version);
    }

    public static (string? Activated, string? Version) TryActivateVersion(
        IReadOnlyList<string> requested,
        IReadOnlyList<string> advertised)
    {
        var newest = SelectNewest(requested, advertised);
        if (newest is null || !TryExtractExtensionVersion(newest, out var version))
        {
            return (null, null);
        }

        return (newest, version);
    }

    public static string? SelectNewest(IReadOnlyList<string> requested, IReadOnlyList<string> advertised)
    {
        ArgumentNullException.ThrowIfNull(requested);
        ArgumentNullException.ThrowIfNull(advertised);

        var advertisedSet = new HashSet<string>(advertised, StringComparer.Ordinal);
        Version? bestVersion = null;
        string? bestUri = null;

        foreach (var candidate in requested)
        {
            if (!advertisedSet.Contains(candidate) || !TryParseSemanticExtensionVersion(candidate, out var semanticVersion))
            {
                continue;
            }

            if (bestVersion is null || semanticVersion > bestVersion)
            {
                bestVersion = semanticVersion;
                bestUri = candidate;
            }
        }

        return bestUri;
    }

    private static bool TryParseExtensionUri(string uri, out A2uiVersion version)
    {
        if (TryParseExtensionUri(uri, out version, out _))
        {
            return true;
        }

        version = default;
        return false;
    }

    private static bool TryParseExtensionUri(string uri, out A2uiVersion version, out Version semanticVersion)
    {
        version = default;
        semanticVersion = new Version(0, 0);
        if (!TryExtractExtensionVersion(uri, out var value))
        {
            return false;
        }

        if (!Version.TryParse(value, out var parsedVersion) || parsedVersion is null)
        {
            return false;
        }

        semanticVersion = parsedVersion;

        return TryMapKnownVersion(value, out version);
    }

    private static bool TryMapKnownVersion(string version, out A2uiVersion mapped)
    {
        switch (version)
        {
            case A2uiConstants.Version08:
                mapped = A2uiVersion.V08;
                return true;
            case A2uiConstants.Version09:
                mapped = A2uiVersion.V09;
                return true;
            case A2uiConstants.Version091:
                mapped = A2uiVersion.V091;
                return true;
            default:
                mapped = default;
                return false;
        }
    }

    private static bool TryExtractExtensionVersion(string uri, out string version)
    {
        version = string.Empty;
        if (string.IsNullOrWhiteSpace(uri) ||
            !uri.StartsWith(A2uiExtensionBaseUri, StringComparison.Ordinal) ||
            !uri.Contains("/v", StringComparison.Ordinal))
        {
            return false;
        }

        var marker = uri.LastIndexOf("/v", StringComparison.Ordinal);
        if (marker < 0 || marker + 2 >= uri.Length)
        {
            return false;
        }

        version = uri[(marker + 2)..];
        return !string.IsNullOrWhiteSpace(version);
    }

    private static bool TryParseSemanticExtensionVersion(string uri, out Version semanticVersion)
    {
        semanticVersion = new Version(0, 0);
        if (string.IsNullOrWhiteSpace(uri) ||
            !uri.StartsWith(A2uiExtensionBaseUri, StringComparison.Ordinal) ||
            !uri.Contains("/v", StringComparison.Ordinal))
        {
            return false;
        }

        var marker = uri.LastIndexOf("/v", StringComparison.Ordinal);
        if (marker < 0 || marker + 2 >= uri.Length)
        {
            return false;
        }

        var value = uri[(marker + 2)..];
        if (!Version.TryParse(value, out var parsedVersion) || parsedVersion is null)
        {
            return false;
        }

        semanticVersion = parsedVersion;
        return true;
    }
}
