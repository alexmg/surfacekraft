
namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Base class for providers that load a parsed <see cref="A2uiCatalog"/>.
/// </summary>
public abstract class CatalogProvider
{
    /// <summary>
    /// Loads and returns the <see cref="A2uiCatalog"/>.
    /// </summary>
    public abstract A2uiCatalog Load();
}
