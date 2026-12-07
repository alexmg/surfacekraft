namespace Surfacekraft.A2ui.SourceGenerator.Model;

internal sealed record FunctionArgModel(
    string WireName,
    string ParameterName,
    string? Description,
    bool IsRequired,
    PropertyTypeRef TypeRef);
