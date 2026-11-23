using A2UI.AgentSdk.Schema;

namespace A2UI.AgentSdk.CatalogTransformers;

public abstract class CatalogTransformer
{
    public abstract A2uiCatalog Transform(A2uiCatalog catalog);
}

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

public sealed class FunctionPruningTransformer : CatalogTransformer
{
    public FunctionPruningTransformer(IEnumerable<string>? allowedFunctions = null)
    {
        AllowedFunctions = allowedFunctions is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : allowedFunctions.ToHashSet(StringComparer.Ordinal);
    }

    public IReadOnlySet<string> AllowedFunctions { get; }

    public override A2uiCatalog Transform(A2uiCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var keptComponents = catalog.Components.Values.ToList();
        var keptFunctions = catalog.Functions
            .Where(kv => AllowedFunctions.Contains(kv.Key))
            .Select(kv => kv.Value)
            .ToList();
        return catalog.CopyWith(components: keptComponents, functions: keptFunctions);
    }
}
