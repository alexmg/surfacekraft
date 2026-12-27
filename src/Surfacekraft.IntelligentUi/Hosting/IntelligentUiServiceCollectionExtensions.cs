using Microsoft.Extensions.DependencyInjection;
using Surfacekraft.A2ui.Hosting.AgUi;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Dependency injection registration helpers for Open Intelligent UI AG-UI hosting.
/// </summary>
public static class IntelligentUiServiceCollectionExtensions
{
    /// <summary>
    /// Registers AG-UI server hosting (<c>AddAGUIServer()</c>) and <see cref="ActiveRunRegistry"/>
    /// required by <see cref="IntelligentUiWidgetAguiAgent"/>.
    /// </summary>
    public static IServiceCollection AddIntelligentUiHosting(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddA2uiAguiHosting();
    }
}
