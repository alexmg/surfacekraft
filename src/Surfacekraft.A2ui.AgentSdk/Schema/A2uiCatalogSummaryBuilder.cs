using System.Text;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Builds concise, deterministic, token-budgeted capability summaries and visualization coverage hints
/// from an <see cref="A2uiCatalog"/> for hybrid presentation routers.
/// </summary>
public static class A2uiCatalogSummaryBuilder
{
    /// <summary>Default maximum character budget for generated catalog summaries.</summary>
    public const int DefaultMaxChars = 1500;

    /// <summary>
    /// Generates a concise, deterministic capability summary describing <paramref name="catalog"/>'s
    /// components, detected visual capability categories, and optional <paramref name="macroNames"/>.
    /// </summary>
    public static string Build(
        A2uiCatalog catalog,
        IEnumerable<string>? macroNames = null,
        int maxChars = DefaultMaxChars)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxChars, 0);

        var componentNames = catalog.Components.Keys
            .OrderBy(static n => n, StringComparer.Ordinal)
            .ToList();

        var visualizations = GetSupportedVisualizationKinds(catalog);
        var macros = macroNames?
            .Where(static m => !string.IsNullOrWhiteSpace(m))
            .Select(static m => m.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static m => m, StringComparer.Ordinal)
            .ToList();

        var sb = new StringBuilder();
        sb.Append($"A2UI catalog '{catalog.CatalogId}' (v{catalog.ProtocolVersion}, {componentNames.Count} components)");
        if (!string.IsNullOrWhiteSpace(catalog.Description))
        {
            sb.Append(": ").Append(catalog.Description.Trim());
        }

        sb.Append('.');

        if (visualizations.Count > 0)
        {
            sb.Append(" Covers: ").Append(string.Join(", ", visualizations)).Append('.');
        }

        if (macros is { Count: > 0 })
        {
            sb.Append(" Macros: ").Append(string.Join(", ", macros)).Append('.');
        }

        if (componentNames.Count > 0 && sb.Length + 16 < maxChars)
        {
            sb.Append(" Components: ");
            var included = 0;
            for (var i = 0; i < componentNames.Count; i++)
            {
                var name = componentNames[i];
                var sep = i == 0 ? string.Empty : ", ";
                var remainingSuffix = i < componentNames.Count - 1
                    ? $", ... (+{componentNames.Count - i} more)"
                    : string.Empty;

                if (sb.Length + sep.Length + name.Length + remainingSuffix.Length > maxChars)
                {
                    if (included > 0)
                    {
                        sb.Append($", ... (+{componentNames.Count - included} more)");
                    }

                    break;
                }

                sb.Append(sep).Append(name);
                included++;
            }

            sb.Append('.');
        }

        var result = sb.ToString();
        return result.Length <= maxChars ? result : result[..maxChars];
    }

    /// <summary>
    /// Infers the canonical presentation-router visualization kinds natively supported by
    /// <paramref name="catalog"/>'s declared component set.
    /// </summary>
    public static IReadOnlyList<string> GetSupportedVisualizationKinds(A2uiCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var names = catalog.Components.Keys.ToList();
        var kinds = new List<string>();

        if (HasAny(names, "Table", "DataTable", "DataGrid")) kinds.Add("table");
        if (HasAny(names, "Card", "Metric", "Stat", "Kpi", "Badge", "Grid", "Column", "Row")) kinds.Add("dashboard");
        if (HasAny(names, "TextField", "Input", "Select", "ChoicePicker", "CheckBox", "Switch", "Slider", "DateTimeInput", "Form")) kinds.Add("form");
        if (HasAny(names, "BarChart", "Chart")) kinds.Add("bar_chart");
        if (HasAny(names, "LineChart", "AreaChart", "Sparkline", "Chart")) kinds.Add("line_chart");
        if (HasAny(names, "ScatterChart", "ScatterPlot", "Chart")) kinds.Add("scatter_plot");
        if (HasAny(names, "PieChart", "DonutChart", "RingChart", "Chart")) kinds.Add("part_to_whole");
        if (HasAny(names, "Map", "GeoMap", "MapView", "LeafletMap")) kinds.Add("map");

        return kinds;
    }

    private static bool HasAny(List<string> componentNames, params string[] keywords)
    {
        foreach (var name in componentNames)
        {
            foreach (var kw in keywords)
            {
                if (name.Contains(kw, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
