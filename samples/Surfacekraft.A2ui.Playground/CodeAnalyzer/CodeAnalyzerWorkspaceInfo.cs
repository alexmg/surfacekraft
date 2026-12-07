
namespace Surfacekraft.A2ui.Playground.CodeAnalyzer;

public sealed record CodeAnalyzerWorkspaceInfo(
    string Name,
    string Path,
    string? SolutionRoot,
    int ProjectCount,
    IReadOnlyList<string> Projects,
    int SdkStyleCount = 0,
    int LegacyCount = 0);
