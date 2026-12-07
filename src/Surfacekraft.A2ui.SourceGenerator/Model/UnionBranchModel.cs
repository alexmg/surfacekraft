namespace Surfacekraft.A2ui.SourceGenerator.Model;

internal sealed record UnionBranchModel(
    UnionBranchKind Kind,
    string PropertyName,
    string? TypeName = null,
    EquatableArray<string> DiscriminatorKeys = default);
