namespace Surfacekraft.A2ui.SourceGenerator.Model;

internal sealed record CatalogParseResult(
    CatalogModel? Catalog,
    EquatableArray<DiagnosticInfo> Diagnostics);
