using Microsoft.Extensions.AI;

namespace A2uiPlayground.Sample;

public enum CodeLensConnectionStatus
{
    Disabled,
    Starting,
    Ready,
    Unavailable,
}

public sealed record CodeLensSolutionInfo(
    string? Name,
    string Path,
    bool IsActive,
    bool IsTrusted,
    int ProjectCount,
    IReadOnlyList<string> Projects);

public sealed record CodeLensSolutionState(
    CodeLensConnectionStatus Status,
    string? StatusMessage,
    string? DefaultSolutionPath,
    CodeLensSolutionInfo? ActiveSolution,
    IReadOnlyList<CodeLensSolutionInfo> Solutions,
    IReadOnlyList<string> TrustedPaths);

public sealed record CodeLensTaskStartResult(
    bool Started,
    string? TaskId,
    string? Error,
    CodeLensSolutionState State);

public sealed record CodeLensTaskPollResult(
    string Status,
    long ElapsedMs,
    int LoadedProjects,
    int TotalProjects,
    string? Message,
    string? Error,
    bool? IsTrusted);

public sealed record CodeLensOperationResult(
    bool Success,
    string? Error,
    CodeLensSolutionState State);

public sealed record SolutionManifestScan(
    int ProjectCount,
    IReadOnlyList<string> ProjectNames);

/// <summary>
/// Abstraction over the Roslyn CodeLens MCP connection and solution-lifecycle operations
/// so Playground endpoints, agents, and backend tests can share a clean mockable contract.
/// </summary>
public interface IRoslynCodeLensService
{
    CodeLensConnectionStatus Status { get; }
    string? StatusMessage { get; }
    string? ActiveSolutionPath { get; }
    IReadOnlyList<AIFunction> AnalysisTools { get; }

    Task EnsureConnectedAsync(CancellationToken cancellationToken = default);

    Task<CodeLensSolutionState> GetSolutionStateAsync(CancellationToken cancellationToken = default);

    Task<CodeLensTaskStartResult> StartLoadSolutionAsync(
        string path,
        IReadOnlyList<string>? include = null,
        IReadOnlyList<string>? rootProjects = null,
        CancellationToken cancellationToken = default);

    Task<CodeLensTaskPollResult> GetTaskStatusAsync(
        string taskId,
        int waitSeconds = 1,
        CancellationToken cancellationToken = default);

    Task<CodeLensOperationResult> SetActiveSolutionAsync(
        string nameOrPath,
        CancellationToken cancellationToken = default);

    Task<CodeLensOperationResult> UnloadSolutionAsync(
        string nameOrPath,
        CancellationToken cancellationToken = default);

    Task<CodeLensOperationResult> TrustSolutionAsync(
        string path,
        string scope = "session",
        CancellationToken cancellationToken = default);

    SolutionManifestScan ScanSolutionManifest(string path);
}
