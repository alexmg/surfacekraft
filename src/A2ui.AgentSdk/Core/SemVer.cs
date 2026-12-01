
namespace A2ui.AgentSdk.Core;

public sealed record SemVer(
    int Major,
    int Minor,
    int Patch,
    IReadOnlyList<string> Prerelease,
    IReadOnlyList<string> Build);
