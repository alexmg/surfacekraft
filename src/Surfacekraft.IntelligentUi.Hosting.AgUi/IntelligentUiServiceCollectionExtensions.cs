using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Surfacekraft.A2ui.Hosting.AgUi;

namespace Surfacekraft.IntelligentUi.Hosting.AgUi;

/// <summary>
/// Dependency injection registration helpers for Open Intelligent UI AG-UI hosting.
/// </summary>
public static class IntelligentUiServiceCollectionExtensions
{
    /// <summary>
    /// Registers AG-UI server hosting (<c>AddAGUIServer()</c>), <see cref="ActiveRunRegistry"/>,
    /// and a default <see cref="IntelligentUiHostFunctionRegistry"/> required by
    /// <see cref="IntelligentUiWidgetAguiAgent"/> and <see cref="IntelligentUiAguiAgent"/>.
    /// </summary>
    public static IServiceCollection AddIntelligentUiHosting(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddA2uiAguiHosting();
        services.TryAddSingleton<IntelligentUiHostFunctionRegistry>();
        return services;
    }

    /// <summary>
    /// Registers and configures typed server-mediated <see cref="IntelligentUiHostFunction"/> definitions
    /// exposed to Intelligent UI sandboxes via <see cref="IntelligentUiSandboxEndpointExtensions.MapIntelligentUiSandboxEndpoints"/>.
    /// </summary>
    public static IServiceCollection AddIntelligentUiHostFunctions(
        this IServiceCollection services,
        Action<IntelligentUiHostFunctionRegistry> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddIntelligentUiHosting();
        var existing = services.FirstOrDefault(static d => d.ServiceType == typeof(IntelligentUiHostFunctionRegistry));
        if (existing?.ImplementationInstance is IntelligentUiHostFunctionRegistry instance)
        {
            configure(instance);
            return services;
        }

        var registry = new IntelligentUiHostFunctionRegistry();
        configure(registry);
        services.Replace(ServiceDescriptor.Singleton(registry));
        return services;
    }
}
