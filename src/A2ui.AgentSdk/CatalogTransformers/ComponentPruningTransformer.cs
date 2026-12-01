using A2ui.AgentSdk.Schema;

namespace A2ui.AgentSdk.CatalogTransformers;

public sealed class ComponentPruningTransformer : CatalogTransformer
{
    public ComponentPruningTransformer(IEnumerable<string>? allowedComponents = null)
    {
        AllowedComponents = allowedComponents is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : allowedComponents.ToHashSet(StringComparer.Ordinal);
    }

    public IReadOnlySet<string> AllowedComponents { get; }

    public override A2uiCatalog Transform(A2uiCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var keptComponents = catalog.Components
            .Where(kv => AllowedComponents.Contains(kv.Key))
            .Select(kv => kv.Value)
            .ToList();
        var keptFunctions = catalog.Functions.Values.ToList();
        return catalog.CopyWith(components: keptComponents, functions: keptFunctions);
    }
}
