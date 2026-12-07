namespace Surfacekraft.A2ui.SourceGenerator.Model;

internal sealed record FunctionModel(
    string WireName,
    string MethodName,
    string? Description,
    string? ReturnType,
    EquatableArray<FunctionArgModel> Args);
