using A2ui.AgentSdk.Schema;

namespace A2ui.AgentSdk.CatalogTransformers;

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
