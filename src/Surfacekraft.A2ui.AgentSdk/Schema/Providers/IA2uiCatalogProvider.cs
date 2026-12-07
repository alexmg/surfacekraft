using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Provides raw A2UI catalog schema JSON objects.
/// </summary>
public interface IA2uiCatalogProvider
{
    /// <summary>
    /// Loads and returns the raw catalog JSON schema object.
    /// </summary>
    JsonObject Load();
}
