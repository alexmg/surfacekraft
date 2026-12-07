
namespace Surfacekraft.A2ui.Playground.CodeAnalyzer;

public sealed record SolutionManifestScan(
    int ProjectCount,
    IReadOnlyList<string> ProjectNames);
