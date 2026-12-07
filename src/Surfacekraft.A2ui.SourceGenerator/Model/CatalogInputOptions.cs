namespace Surfacekraft.A2ui.SourceGenerator.Model;

internal sealed record CatalogInputOptions(
    string FilePath,
    string Content,
    string? ExplicitCatalogFlag,
    string? NamespaceOverride,
    string? GlobalNamespace,
    string? RootNamespace,
    string? ClassNameOverride,
    string? ProtocolVersionOverride,
    string? IncludeComponents,
    string? ExcludeComponents,
    string? Accessibility,
    bool EmitDefaultCatalogId);
