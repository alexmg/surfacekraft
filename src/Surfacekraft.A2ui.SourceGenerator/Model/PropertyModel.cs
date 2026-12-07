namespace Surfacekraft.A2ui.SourceGenerator.Model;

internal sealed record PropertyModel(
    string WireName,
    string CSharpName,
    string ParameterName,
    string? SnakeCaseAlias,
    string? Description,
    string? DefaultDoc,
    bool IsRequired,
    bool IsChildSlot,
    PropertyTypeRef TypeRef);
