
namespace Surfacekraft.A2ui.Playground.Catalogs;

public sealed record CatalogInspectionPayload(
    string ActiveCatalogId,
    IReadOnlyList<CatalogInspectionEntry> Catalogs);
