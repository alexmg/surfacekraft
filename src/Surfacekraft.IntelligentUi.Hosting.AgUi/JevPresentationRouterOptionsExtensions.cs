using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.IntelligentUi.Hosting.AgUi;

/// <summary>
/// A2UI catalog helpers for <see cref="JevPresentationRouterOptions"/>.
/// </summary>
public static class JevPresentationRouterOptionsExtensions
{
    /// <summary>
    /// Configures <see cref="JevPresentationRouterOptions.VisualizationModeMap"/> so every visualization
    /// kind natively covered by <paramref name="catalog"/> (tables, dashboards, forms, charts, maps)
    /// routes to <see cref="PresentationMode.A2ui"/> while uncovered visual types stay on
    /// <see cref="PresentationMode.IntelligentUi"/>.
    /// </summary>
    public static JevPresentationRouterOptions WithA2uiCatalog(
        this JevPresentationRouterOptions options,
        A2uiCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(catalog);

        foreach (var kind in A2uiCatalogSummaryBuilder.GetSupportedVisualizationKinds(catalog))
        {
            options.VisualizationModeMap[kind] = PresentationMode.A2ui;
        }

        return options;
    }
}
