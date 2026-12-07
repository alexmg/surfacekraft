using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Loads an A2UI catalog schema from a local filesystem path or <c>file://</c> URI.
/// </summary>
public sealed class FileSystemCatalogProvider : CatalogProvider, IA2uiCatalogProvider
{
    /// <summary>
    /// Initializes a new <see cref="FileSystemCatalogProvider"/> with optional string protocol version and catalog identifier overrides.
    /// </summary>
    public FileSystemCatalogProvider(
        string path,
        string? protocolVersion = null,
        string? catalogId = null)
    {
        Path = path;
        ProtocolVersion = protocolVersion;
        CatalogId = catalogId;
    }

    /// <summary>
    /// Initializes a new <see cref="FileSystemCatalogProvider"/> targeting the specified <see cref="A2uiVersion"/>.
    /// </summary>
    public FileSystemCatalogProvider(
        string path,
        A2uiVersion protocolVersion,
        string? catalogId = null)
        : this(path, protocolVersion.CanonicalValue(), catalogId)
    {
    }

    /// <summary>
    /// Gets the filesystem path or <c>file://</c> URI of the catalog document.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// Gets the optional protocol version override.
    /// </summary>
    public string? ProtocolVersion { get; }

    /// <summary>
    /// Gets the optional catalog identifier override.
    /// </summary>
    public string? CatalogId { get; }

    /// <inheritdoc />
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
