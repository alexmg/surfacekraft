namespace Surfacekraft.A2ui.SourceGenerator.Model;

internal sealed record EnumModel(
    string Name,
    string? Description,
    EquatableArray<EnumMemberModel> Members);
