using Surfacekraft.A2ui.Hosting.AgUi;
using Microsoft.Extensions.DependencyInjection;

namespace Surfacekraft.A2ui.Hosting.CopilotKit;

/// <summary>
/// Dependency injection registration helpers for CopilotKit A2UI hosting over AG-UI.
/// </summary>
public static class CopilotKitServiceCollectionExtensions
{
    /// <summary>
    /// Registers AG-UI server hosting and <see cref="ActiveRunRegistry"/> required by CopilotKit Runtime endpoints.
    /// </summary>
    public static IServiceCollection AddA2uiCopilotKitHosting(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddA2uiAguiHosting();
    }
}
