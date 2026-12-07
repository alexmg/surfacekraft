using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Playground.CodeAnalyzer;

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
