using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Provides an A2UI catalog from an in-memory <see cref="JsonNode"/> document.
/// </summary>
public sealed class InMemoryCatalogProvider : CatalogProvider, IA2uiCatalogProvider
{
    private readonly JsonNode? _catalog;

    /// <summary>
    /// Initializes a new <see cref="InMemoryCatalogProvider"/> from a JSON catalog document.
    /// </summary>
    public InMemoryCatalogProvider(
        JsonNode? catalog,
        string? protocolVersion = null,
        string? catalogId = null)
    {
        _catalog = catalog?.DeepClone();
        ProtocolVersion = protocolVersion;
        CatalogId = catalogId;
    }

    /// <summary>
    /// Initializes a new <see cref="InMemoryCatalogProvider"/> targeting the specified <see cref="A2uiVersion"/>.
    /// </summary>
    public InMemoryCatalogProvider(
        JsonNode? catalog,
        A2uiVersion protocolVersion,
        string? catalogId = null)
        : this(catalog, protocolVersion.CanonicalValue(), catalogId)
    {
    }

    /// <summary>
    /// Gets the underlying catalog <see cref="JsonObject"/>, if the supplied node is an object.
    /// </summary>
    public JsonObject? Catalog => _catalog as JsonObject;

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
