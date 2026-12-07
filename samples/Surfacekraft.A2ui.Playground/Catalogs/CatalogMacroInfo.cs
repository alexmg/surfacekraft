
namespace Surfacekraft.A2ui.Playground.Catalogs;

public sealed record CatalogMacroInfo(
    string Name,
    string? Description,
    IReadOnlyList<CatalogMacroParameterInfo> Parameters);
