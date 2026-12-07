
namespace Surfacekraft.A2ui.AgentSdk.Core;

/// <summary>
/// Parsed Semantic Versioning 2.0 components for an A2UI protocol or catalog version.
/// </summary>
/// <param name="Major">Major version component.</param>
/// <param name="Minor">Minor version component.</param>
/// <param name="Patch">Patch version component.</param>
/// <param name="Prerelease">Prerelease dot-separated identifiers.</param>
/// <param name="Build">Build metadata dot-separated identifiers.</param>
public sealed record SemVer(
    int Major,
    int Minor,
    int Patch,
    IReadOnlyList<string> Prerelease,
    IReadOnlyList<string> Build);
