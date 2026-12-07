namespace Surfacekraft.A2ui.SourceGenerator.Model;

internal sealed record UnionModel(
    string Name,
    string? Description,
    EquatableArray<UnionBranchModel> Branches);
