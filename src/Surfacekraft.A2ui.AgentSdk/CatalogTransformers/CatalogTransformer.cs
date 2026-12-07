using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.CatalogTransformers;

/// <summary>
/// Base class for transforms that produce a modified <see cref="A2uiCatalog"/>.
/// </summary>
public abstract class CatalogTransformer
{
    /// <summary>
    /// Transforms <paramref name="catalog"/> and returns the resulting <see cref="A2uiCatalog"/>.
    /// </summary>
    public abstract A2uiCatalog Transform(A2uiCatalog catalog);
}
