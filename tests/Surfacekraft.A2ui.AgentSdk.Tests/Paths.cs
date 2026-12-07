
namespace Surfacekraft.A2ui.AgentSdk.Tests;

internal static class Paths
{
    internal static string GetSubmoduleRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var submodule = Path.Combine(current.FullName, "A2UI");
            if (Directory.Exists(submodule))
            {
                return submodule;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not find repository root containing submodule directory.");
    }

    internal static string GetPlaygroundRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var playground = Path.Combine(current.FullName, "samples", "Surfacekraft.A2ui.Playground", "ClientApp");
            if (Directory.Exists(playground))
            {
                return playground;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not find repository root containing samples/Surfacekraft.A2ui.Playground/ClientApp directory.");
    }
}
