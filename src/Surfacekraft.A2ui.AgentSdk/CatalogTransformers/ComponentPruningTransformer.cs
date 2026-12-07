using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.CatalogTransformers;

/// <summary>
/// A <see cref="CatalogTransformer"/> that retains only a specified set of allowed components.
/// </summary>
public sealed class ComponentPruningTransformer : CatalogTransformer
{
    /// <summary>
    /// Initializes a new <see cref="ComponentPruningTransformer"/> keeping only <paramref name="allowedComponents"/>.
    /// </summary>
    public ComponentPruningTransformer(IEnumerable<string>? allowedComponents = null)
    {
        AllowedComponents = allowedComponents is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : allowedComponents.ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// Gets the set of component names preserved by this transformer.
    /// </summary>
    public IReadOnlySet<string> AllowedComponents { get; }

    /// <inheritdoc />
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
