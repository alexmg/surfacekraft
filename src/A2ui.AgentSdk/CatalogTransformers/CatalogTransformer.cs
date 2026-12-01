using A2ui.AgentSdk.Schema;

namespace A2ui.AgentSdk.CatalogTransformers;

public abstract class CatalogTransformer
{
    public abstract A2uiCatalog Transform(A2uiCatalog catalog);
}
