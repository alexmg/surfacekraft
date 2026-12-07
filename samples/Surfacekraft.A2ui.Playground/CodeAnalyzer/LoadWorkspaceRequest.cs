
namespace Surfacekraft.A2ui.Playground.CodeAnalyzer;

internal sealed record LoadWorkspaceRequest(
    string Path,
    bool? IncludeProjects = true);
