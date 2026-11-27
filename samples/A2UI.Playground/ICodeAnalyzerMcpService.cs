using Microsoft.Extensions.AI;

namespace A2uiPlayground.Sample;

public enum CodeAnalyzerConnectionStatus
{
    Disabled,
    Starting,
    Ready,
    Unavailable,
}

public sealed record CodeAnalyzerWorkspaceInfo(
    string Name,
    string Path,
    string? SolutionRoot,
    int ProjectCount,
    IReadOnlyList<string> Projects,
    int SdkStyleCount = 0,
    int LegacyCount = 0);

public sealed record CodeAnalyzerWorkspaceState(
    CodeAnalyzerConnectionStatus Status,
    string? StatusMessage,
    string? DefaultSolutionPath,
    CodeAnalyzerWorkspaceInfo? ActiveWorkspace,
    bool FileWatcherEnabled,
    string? FileWatcherState,
    string? ProviderName = "Glider Roslyn MCP");

public sealed record CodeAnalyzerOperationResult(
    bool Success,
    string? Error,
    CodeAnalyzerWorkspaceState State);

public sealed record SolutionManifestScan(
    int ProjectCount,
    IReadOnlyList<string> ProjectNames);

/// <summary>
/// Generic abstraction over the static code analyzer MCP connection and single-workspace
/// lifecycle operations so Playground endpoints, agents, and tests remain decoupled from
/// any specific Roslyn MCP server implementation.
/// </summary>
public interface ICodeAnalyzerMcpService
{
    CodeAnalyzerConnectionStatus Status { get; }
    string? StatusMessage { get; }
    string? ActiveWorkspacePath { get; }
    IReadOnlyList<AIFunction> AnalysisTools { get; }

    Task EnsureConnectedAsync(CancellationToken cancellationToken = default);

    Task<CodeAnalyzerWorkspaceState> GetWorkspaceStateAsync(CancellationToken cancellationToken = default);

    Task<CodeAnalyzerOperationResult> LoadWorkspaceAsync(
        string path,
        bool includeProjects = true,
        CancellationToken cancellationToken = default);

    Task<CodeAnalyzerOperationResult> ReloadWorkspaceAsync(
        bool includeProjects = true,
        CancellationToken cancellationToken = default);

    Task<CodeAnalyzerOperationResult> UnloadWorkspaceAsync(
        CancellationToken cancellationToken = default);

    SolutionManifestScan ScanSolutionManifest(string path);
}
