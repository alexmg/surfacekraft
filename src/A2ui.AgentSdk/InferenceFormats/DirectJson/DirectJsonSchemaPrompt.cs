using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.InferenceFormats.Shared;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Utils;

namespace A2ui.AgentSdk.InferenceFormats.DirectJson;

public static class DirectJsonSchemaPrompt
{
    public const string A2uiSchemaBlockStart = "---BEGIN A2UI JSON SCHEMA---";
    public const string A2uiSchemaBlockEnd = "---END A2UI JSON SCHEMA---";
    public const string CatalogSchemaHeader = "### Catalog Schema:";

    private static readonly JsonSerializerOptions CompactRelaxedOptions = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string ProtocolSchemaPrompt(
        IReadOnlyList<A2uiCatalog> catalogs,
        IReadOnlyList<string>? allowedMessages = null)
    {
        var checkedCatalogs = CatalogHelpers.CheckCatalogs(catalogs);
        var version = CatalogHelpers.CatalogsProtocolVersion(checkedCatalogs);
        var ver = A2uiVersionExtensions.ToProtocolVersion(version);
        var a2rSchema = SchemaPruning.LoadAgentToRendererSchema(version);
        if (allowedMessages is not null)
        {
            a2rSchema = SchemaPruning.PruneMessagesSchema(a2rSchema, ver.CanonicalValue(), allowedMessages);
        }

        var catalogDocs = checkedCatalogs.Select(c => c.ToJson()).ToArray();
        var referencing = new List<JsonObject>(catalogDocs) { a2rSchema };
        var rawCommon = SchemaPruning.LoadCommonTypesSchema(version);
        var commonTypes = SchemaPruning.PruneCommonTypesSchema(rawCommon, referencing.ToArray());

        var heading = ver == A2uiVersion.V10
            ? "### Agent to Renderer Schema:"
            : "### Server To Client Schema:";
        var parts = new List<string>
        {
            $"{A2uiSchemaBlockStart}\n\n{heading}\n{SerializeCompactJson(a2rSchema)}",
        };

        if (commonTypes["$defs"] is JsonObject defs && defs.Count > 0)
        {
            parts.Add($"### Common Types Schema:\n{SerializeCompactJson(commonTypes)}");
        }

        parts.Add(A2uiSchemaBlockEnd);
        return string.Join("\n\n", parts);
    }

    public static string CatalogSchemaPrompt(IReadOnlyList<A2uiCatalog> catalogs)
    {
        var checkedCatalogs = CatalogHelpers.CheckCatalogs(catalogs);
        var blocks = new List<string>();
        foreach (var cat in checkedCatalogs)
        {
            var catDoc = cat.ToJson();
            blocks.Add(
                $"{A2uiSchemaBlockStart}\n\n{CatalogSchemaHeader}\n{SerializeCompactJson(catDoc)}\n\n{A2uiSchemaBlockEnd}");
        }

        return string.Join("\n\n", blocks);
    }

    public static string RenderSchemaDefinitions(
        IReadOnlyList<A2uiCatalog> catalogs,
        AgentCallableFunctions? agentConnectedFunctions = null,
        IReadOnlyList<string>? allowedMessages = null)
    {
        var protocolBlock = ProtocolSchemaPrompt(catalogs, allowedMessages);
        var catalogBlock = CatalogSchemaPrompt(catalogs);
        return $"{protocolBlock}\n\n{catalogBlock}";
    }

    /// <summary>
    /// Formats a JsonNode using compact JSON without spaces (<c>separators=(",", ":")</c>).
    /// </summary>
    public static string SerializeCompactJson(JsonNode? node) =>
        node is null ? "null" : node.ToJsonString(CompactRelaxedOptions);

    /// <summary>
    /// Formats a JsonNode matching Python's default <c>json.dumps(obj)</c> spacing (<c>": "</c> and <c>", "</c>).
    /// </summary>
    public static string SerializePythonStyleJson(JsonNode? node)
    {
        if (node is null)
        {
            return "null";
        }

        if (node is JsonObject obj)
        {
            if (obj.Count == 0)
            {
                return "{}";
            }

            var props = new List<string>(obj.Count);
            foreach (var (k, v) in obj)
            {
                var keyJson = JsonValue.Create(k)!.ToJsonString(CompactRelaxedOptions);
                props.Add($"{keyJson}: {SerializePythonStyleJson(v)}");
            }

            return "{" + string.Join(", ", props) + "}";
        }

        if (node is JsonArray arr)
        {
            if (arr.Count == 0)
            {
                return "[]";
            }

            var items = new List<string>(arr.Count);
            foreach (var item in arr)
            {
                items.Add(SerializePythonStyleJson(item));
            }

            return "[" + string.Join(", ", items) + "]";
        }

        return node.ToJsonString(CompactRelaxedOptions);
    }
}
