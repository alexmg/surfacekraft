using System.Text.Json.Nodes;

namespace A2UI.AgentSdk.Schema;

public sealed class FileSystemCatalogProvider(string path) : IA2uiCatalogProvider
{
    public JsonObject Load()
    {
        try
        {
            var content = File.ReadAllText(path);
            return JsonNode.Parse(content)?.AsObject()
                ?? throw new IOException($"Could not parse schema from {path}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            throw new IOException($"Could not load schema from {path}: {ex.Message}", ex);
        }
    }
}
