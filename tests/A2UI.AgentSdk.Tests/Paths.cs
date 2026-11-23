using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace A2UI.AgentSdk.Tests;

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

    internal static string GetCopilotKitSubmoduleRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var submodule = Path.Combine(current.FullName, "CopilotKit");
            if (Directory.Exists(submodule))
            {
                return submodule;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not find repository root containing CopilotKit submodule directory.");
    }
}
