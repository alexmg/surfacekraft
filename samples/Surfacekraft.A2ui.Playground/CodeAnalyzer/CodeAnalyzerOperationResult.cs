
namespace Surfacekraft.A2ui.Playground.CodeAnalyzer;

public sealed record CodeAnalyzerOperationResult(
    bool Success,
    string? Error,
    CodeAnalyzerWorkspaceState State);
