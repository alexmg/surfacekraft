using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;

namespace Surfacekraft.A2ui.AgentSdk.A2a;

/// <summary>
/// Helpers for negotiating the A2UI A2A protocol extension and wrapping A2UI payloads in A2A data parts.
/// </summary>
public static class A2uiA2a
{
    /// <summary>Base URI prefix for versioned A2UI A2A extension identifiers.</summary>
    public const string A2uiExtensionBaseUri = "https://a2ui.org/a2a-extension/a2ui";

    /// <summary>Metadata dictionary key storing the A2A data part MIME type.</summary>
    public const string MimeTypeKey = "mimeType";

    /// <summary>Canonical A2UI MIME type (<c>application/a2ui+json</c>) used for v0.9.1+ payloads.</summary>
    public const string A2uiMimeType = "application/a2ui+json";

    /// <summary>Legacy A2UI MIME type (<c>application/json+a2ui</c>) used for v0.8, v0.9, or unversioned payloads.</summary>
    public const string LegacyA2uiMimeType = "application/json+a2ui";

    /// <summary>
    /// Creates an <see cref="A2uiDataPart"/> wrapping a deep clone of <paramref name="a2uiData"/>,
    /// selecting the appropriate A2UI MIME type and injecting <c>version</c> when applicable.
    /// </summary>
    public static A2uiDataPart CreateA2uiPart(JsonNode a2uiData, A2uiVersion? version = null) =>
        CreateA2uiPartCore(a2uiData, version?.CanonicalValue(), version);

    /// <summary>
    /// Creates an <see cref="A2uiDataPart"/> wrapping a deep clone of <paramref name="a2uiData"/>,
    /// parsing <paramref name="version"/> when provided to select the A2UI MIME type and wire version field.
    /// </summary>
    public static A2uiDataPart CreateA2uiPart(JsonNode a2uiData, string? version) =>
        CreateA2uiPartCore(
            a2uiData,
            version,
            !string.IsNullOrWhiteSpace(version) && A2uiVersionExtensions.TryToProtocolVersion(version, out var parsed)
                ? parsed
                : null);

    private static A2uiDataPart CreateA2uiPartCore(
        JsonNode a2uiData,
        string? rawVersion,
        A2uiVersion? parsedVersion)
    {
        ArgumentNullException.ThrowIfNull(a2uiData);

        if (rawVersion is null &&
            a2uiData is JsonObject msgObj &&
            msgObj.TryGetPropertyValue("version", out var msgVerNode) &&
            msgVerNode is JsonValue msgVerVal &&
            msgVerVal.TryGetValue<string>(out var msgVerStr))
        {
            rawVersion = msgVerStr;
            if (A2uiVersionExtensions.TryToProtocolVersion(msgVerStr, out var inferred))
            {
                parsedVersion = inferred;
            }
        }

        var normalizedNumber = rawVersion?.Trim().TrimStart('v', 'V');
        var mimeType = rawVersion is null || normalizedNumber is "0.8" or "0.9"
            ? LegacyA2uiMimeType
            : A2uiMimeType;

        JsonNode clonedData;
        if (parsedVersion is { } knownVersion &&
            knownVersion != A2uiVersion.V08 &&
            a2uiData is JsonObject sourceObj &&
            !sourceObj.ContainsKey("version"))
        {
            var enriched = new JsonObject
            {
                ["version"] = knownVersion.WireValue(),
            };
            foreach (var kv in sourceObj)
            {
                enriched[kv.Key] = kv.Value?.DeepClone();
            }

            clonedData = enriched;
        }
        else
        {
            clonedData = a2uiData.DeepClone();
        }

        return new A2uiDataPart(clonedData, new Dictionary<string, object> { [MimeTypeKey] = mimeType });
    }

    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="part"/> has an A2UI MIME type in its metadata.
    /// </summary>
    public static bool IsA2uiPart(A2uiDataPart part) =>
        part.Metadata.TryGetValue(MimeTypeKey, out var value) &&
        value is string mime &&
        (string.Equals(mime, A2uiMimeType, StringComparison.Ordinal) ||
         string.Equals(mime, LegacyA2uiMimeType, StringComparison.Ordinal));

    /// <summary>
    /// Builds an <see cref="A2uiAgentExtension"/> descriptor for an A2A AgentCard advertising <paramref name="version"/>.
    /// </summary>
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
            $"{A2uiExtensionBaseUri}/v{version.CanonicalValue()}",
            "Provides agent driven UI using the A2UI JSON format.",
            parameters.Count > 0 ? parameters : null);
    }

    /// <summary>
    /// Returns <see langword="true"/> if any URI in <paramref name="uris"/> is a valid versioned A2UI A2A extension URI.
    /// </summary>
    public static bool TryActivateExtension(IReadOnlyList<string> uris)
    {
        ArgumentNullException.ThrowIfNull(uris);
        return uris.Any(uri => TryExtractExtensionVersion(uri, out _));
    }

    /// <summary>
    /// Negotiates the newest mutually supported A2UI A2A extension URI between <paramref name="requested"/> and
    /// <paramref name="advertised"/>, mapping its version to <see cref="A2uiVersion"/> when known.
    /// </summary>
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

    /// <summary>
    /// Negotiates the newest mutually supported A2UI A2A extension URI between <paramref name="requested"/> and
    /// <paramref name="advertised"/>, returning the raw extracted version string.
    /// </summary>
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

    /// <summary>
    /// Selects the URI with the highest semantic version that appears in both <paramref name="requested"/> and <paramref name="advertised"/>.
    /// </summary>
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

    private static bool TryMapKnownVersion(string version, out A2uiVersion mapped) =>
        A2uiVersionExtensions.TryToProtocolVersion(version, out mapped);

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
