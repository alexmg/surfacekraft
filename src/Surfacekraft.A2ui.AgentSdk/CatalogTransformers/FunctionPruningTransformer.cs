using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.CatalogTransformers;

/// <summary>
/// A <see cref="CatalogTransformer"/> that retains only a specified set of allowed functions.
/// </summary>
public sealed class FunctionPruningTransformer : CatalogTransformer
{
    /// <summary>
    /// Initializes a new <see cref="FunctionPruningTransformer"/> keeping only <paramref name="allowedFunctions"/>.
    /// </summary>
    public FunctionPruningTransformer(IEnumerable<string>? allowedFunctions = null)
    {
        AllowedFunctions = allowedFunctions is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : allowedFunctions.ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// Gets the set of function names preserved by this transformer.
    /// </summary>
    public IReadOnlySet<string> AllowedFunctions { get; }

    /// <inheritdoc />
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
