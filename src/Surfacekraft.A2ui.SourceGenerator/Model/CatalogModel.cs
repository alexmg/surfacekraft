namespace Surfacekraft.A2ui.SourceGenerator.Model;

internal sealed record CatalogModel(
    string SourceFilePath,
    string HintPrefix,
    string Namespace,
    string ClassName,
    string Accessibility,
    string CatalogId,
    string ProtocolVersionString,
    CatalogProtocol Protocol,
    string? Title,
    string? Description,
    bool EmitDefaultCatalogId,
    EquatableArray<EnumModel> Enums,
    EquatableArray<NestedObjectModel> NestedModels,
    EquatableArray<UnionModel> Unions,
    EquatableArray<ComponentModel> Components,
    EquatableArray<FunctionModel> Functions);
