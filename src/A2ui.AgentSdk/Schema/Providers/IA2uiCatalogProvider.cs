using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Schema;

public interface IA2uiCatalogProvider
{
    JsonObject Load();
}
