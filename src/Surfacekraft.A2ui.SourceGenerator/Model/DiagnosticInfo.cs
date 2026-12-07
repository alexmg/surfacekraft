namespace Surfacekraft.A2ui.SourceGenerator.Model;

internal sealed record DiagnosticInfo(
    DiagnosticKind Kind,
    string FilePath,
    string Detail);
