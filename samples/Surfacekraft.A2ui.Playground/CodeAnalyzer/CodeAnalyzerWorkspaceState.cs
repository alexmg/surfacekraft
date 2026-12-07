
namespace Surfacekraft.A2ui.Playground.CodeAnalyzer;

public sealed record CodeAnalyzerWorkspaceState(
    CodeAnalyzerConnectionStatus Status,
    string? StatusMessage,
    string? DefaultSolutionPath,
    CodeAnalyzerWorkspaceInfo? ActiveWorkspace,
    bool FileWatcherEnabled,
    string? FileWatcherState,
    string? ProviderName = "Glider Roslyn MCP");
