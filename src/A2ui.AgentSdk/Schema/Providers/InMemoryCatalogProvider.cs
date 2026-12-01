using System.Text.Json.Nodes;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Schema;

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
