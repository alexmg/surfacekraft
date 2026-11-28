using System.Text.Json;
using System.Text.Json.Nodes;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Schema;

public sealed class FileSystemCatalogProvider : CatalogProvider, IA2uiCatalogProvider
{
    public FileSystemCatalogProvider(
        string path,
        string? protocolVersion = null,
        string? catalogId = null)
    {
        Path = path;
        ProtocolVersion = protocolVersion;
        CatalogId = catalogId;
    }

    public FileSystemCatalogProvider(
        string path,
        A2uiVersion protocolVersion,
        string? catalogId = null)
        : this(path, protocolVersion.CanonicalValue(), catalogId)
    {
    }

    public string Path { get; }
    public string? ProtocolVersion { get; }
    public string? CatalogId { get; }

    public override A2uiCatalog Load()
    {
        var filePath = ToLocalPath(Path);
        string text;
        try
        {
            text = File.ReadAllText(filePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new A2uiCatalogError($"Cannot read the catalog document '{Path}': {ex.Message}", innerException: ex);
        }

        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(text);
        }
        catch (JsonException ex)
        {
            throw new A2uiCatalogError($"The catalog document '{Path}' is not valid JSON: {ex.Message}", innerException: ex);
        }

        if (parsed is not JsonObject document)
        {
            throw new A2uiCatalogError($"The catalog document '{Path}' is not a JSON object.");
        }

        return CatalogProviderHelpers.LoadCatalogDocument(
            document,
            ProtocolVersion,
            CatalogId,
            $"'{Path}'");
    }

    JsonObject IA2uiCatalogProvider.Load()
    {
        try
        {
            var filePath = ToLocalPath(Path);
            var content = File.ReadAllText(filePath);
            return JsonNode.Parse(content)?.AsObject()
                ?? throw new IOException($"Could not parse schema from {Path}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new IOException($"Could not load schema from {Path}: {ex.Message}", ex);
        }
    }

    private static string ToLocalPath(string rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
        {
            throw new A2uiCatalogError("Catalog path is required.");
        }

        if (Uri.TryCreate(rawPath, UriKind.Absolute, out var uri))
        {
            if (uri.Scheme == Uri.UriSchemeFile)
            {
                return uri.LocalPath;
            }

            if (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            {
                throw new A2uiCatalogError($"HTTP catalog loading is not supported for '{rawPath}'.");
            }
        }

        return rawPath;
    }
}

public sealed class InMemoryCatalogProvider : CatalogProvider, IA2uiCatalogProvider
{
    private readonly JsonNode? _catalog;

    public InMemoryCatalogProvider(
        JsonNode? catalog,
        string? protocolVersion = null,
        string? catalogId = null)
    {
        _catalog = catalog?.DeepClone();
        ProtocolVersion = protocolVersion;
        CatalogId = catalogId;
    }

    public InMemoryCatalogProvider(
        JsonNode? catalog,
        A2uiVersion protocolVersion,
        string? catalogId = null)
        : this(catalog, protocolVersion.CanonicalValue(), catalogId)
    {
    }

    public JsonObject? Catalog => _catalog as JsonObject;
    public string? ProtocolVersion { get; }
    public string? CatalogId { get; }

    public override A2uiCatalog Load()
    {
        if (_catalog is not JsonObject document)
        {
            throw new A2uiCatalogError("The in-memory catalog document is not a mapping.");
        }

        return CatalogProviderHelpers.LoadCatalogDocument(
            document,
            ProtocolVersion,
            CatalogId,
            "The in-memory catalog document");
    }

    JsonObject IA2uiCatalogProvider.Load() =>
        _catalog as JsonObject
            ?? throw new A2uiCatalogError("The in-memory catalog document is not a mapping.");
}

internal static class CatalogProviderHelpers
{
    public static A2uiCatalog LoadCatalogDocument(
        JsonObject document,
        string? protocolVersion,
        string? catalogId,
        string source)
    {
        var settledId = SettleCatalogId(document, catalogId, source);
        var settledVersion = SettleProtocolVersion(document, protocolVersion, source);
        try
        {
            var copy = (JsonObject)document.DeepClone();
            copy["catalogId"] = settledId;
            return A2uiCatalog.FromJson(
                catalogSchema: copy,
                protocolVersion: settledVersion.CanonicalValue(),
                catalogId: settledId);
        }
        catch (A2uiCatalogError)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new A2uiCatalogError($"Failed to load catalog from {source}: {ex.Message}", innerException: ex);
        }
    }

    private static string SettleCatalogId(
        JsonObject document,
        string? providerId,
        string source)
    {
        if (providerId is not null && string.IsNullOrEmpty(providerId))
        {
            throw new A2uiCatalogError("Provider 'catalog_id' must be a non-empty string.");
        }

        if (document.TryGetPropertyValue("catalogId", out var declaredNode) && declaredNode is not null)
        {
            if (declaredNode is not JsonValue val || !val.TryGetValue<string>(out var declared) || string.IsNullOrEmpty(declared))
            {
                throw new A2uiCatalogError($"{source} declares a 'catalogId' that is not a non-empty string.");
            }

            if (providerId is not null && !string.Equals(declared, providerId, StringComparison.Ordinal))
            {
                throw new A2uiCatalogError(
                    $"{source} declares catalog id '{declared}', but the provider was given '{providerId}'.");
            }

            return declared;
        }

        if (providerId is not null)
        {
            return providerId;
        }

        throw new A2uiCatalogError(
            $"{source} declares no 'catalogId' and the provider was given none, so nothing names the catalog.");
    }

    private static A2uiVersion SettleProtocolVersion(
        JsonObject document,
        string? providerVersion,
        string source)
    {
        A2uiVersion? providerPv = null;
        if (providerVersion is not null)
        {
            if (!A2uiVersionExtensions.TryToProtocolVersion(providerVersion, out var parsedProviderPv))
            {
                throw new A2uiCatalogError($"Provider was given invalid protocol version '{providerVersion}'.");
            }

            providerPv = parsedProviderPv;
        }

        if (document.TryGetPropertyValue("protocolVersion", out var declaredNode) && declaredNode is not null)
        {
            if (declaredNode is not JsonValue val || !val.TryGetValue<string>(out var declared) || string.IsNullOrEmpty(declared))
            {
                throw new A2uiCatalogError($"{source} declares a 'protocolVersion' that is not a non-empty string.");
            }

            if (!A2uiVersionExtensions.TryToProtocolVersion(declared, out var docPv))
            {
                throw new A2uiCatalogError($"{source} declares unsupported protocol version '{declared}'.");
            }

            if (providerPv.HasValue && docPv != providerPv.Value)
            {
                throw new A2uiCatalogError(
                    $"{source} declares protocol version '{declared}', but the provider was given '{providerPv.Value.CanonicalValue()}'.");
            }

            return docPv;
        }

        if (providerPv.HasValue)
        {
            return providerPv.Value;
        }

        throw new A2uiCatalogError(
            $"{source} declares no 'protocolVersion' and the provider was given none, so nothing states which protocol it is written against.");
    }
}
