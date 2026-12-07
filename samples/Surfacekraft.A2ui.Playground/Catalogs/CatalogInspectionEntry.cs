
namespace Surfacekraft.A2ui.Playground.Catalogs;

public sealed record CatalogInspectionEntry(
    string Id,
    string Name,
    string CatalogId,
    string ProtocolVersion,
    string Description,
    int ComponentCount,
    int MacroCount,
    IReadOnlyList<string> PrunedComponents,
    IReadOnlyList<CatalogMacroInfo> Macros,
    IReadOnlyList<CatalogComponentInfo> Components,
    CatalogPromptsInfo Prompts);
