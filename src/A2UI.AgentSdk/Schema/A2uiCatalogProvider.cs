using System.Text.Json.Nodes;

namespace A2UI.AgentSdk.Schema;

public interface IA2uiCatalogProvider
{
    JsonObject Load();
}
