using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace A2ui.Hosting.AGUI;

/// <summary>
/// Dependency injection registration helpers for A2UI AG-UI hosting.
/// </summary>
public static class A2uiAguiServiceCollectionExtensions
{
    /// <summary>
    /// Registers AG-UI server hosting (<c>AddAGUIServer()</c>) and <see cref="ActiveRunRegistry"/>.
    /// </summary>
    public static IServiceCollection AddA2uiAguiHosting(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddAGUIServer();
        services.TryAddSingleton<ActiveRunRegistry>();
        return services;
    }
}
