using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;

/// <summary>
/// Renders pruned A2UI protocol and catalog JSON Schema sections for Direct JSON prompts.
/// </summary>
public static class DirectJsonSchemaPrompt
{
    /// <summary>
    /// Opening delimiter line for embedded A2UI JSON Schema prompt blocks.
    /// </summary>
    public const string A2uiSchemaBlockStart = "---BEGIN A2UI JSON SCHEMA---";

    /// <summary>
    /// Closing delimiter line for embedded A2UI JSON Schema prompt blocks.
    /// </summary>
    public const string A2uiSchemaBlockEnd = "---END A2UI JSON SCHEMA---";

    /// <summary>
    /// Section heading preceding each serialized catalog JSON Schema.
    /// </summary>
    public const string CatalogSchemaHeader = "### Catalog Schema:";

    private static readonly JsonSerializerOptions CompactRelaxedOptions = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// Builds the protocol message and pruned common-types JSON Schema prompt block for <paramref name="catalogs"/>.
    /// </summary>
    /// <param name="catalogs">The active catalogs sharing a protocol version.</param>
    /// <param name="allowedMessages">Optional allowlist of A2UI message types to retain in the protocol schema.</param>
    /// <returns>The formatted protocol schema prompt section.</returns>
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

    /// <summary>
    /// Builds the catalog JSON Schema prompt blocks for each catalog in <paramref name="catalogs"/>.
    /// </summary>
    /// <param name="catalogs">The catalogs to serialize.</param>
    /// <returns>The formatted catalog schema prompt blocks.</returns>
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

    /// <summary>
    /// Renders both the protocol schema prompt block and all catalog schema prompt blocks.
    /// </summary>
    /// <param name="catalogs">The active catalogs.</param>
    /// <param name="agentConnectedFunctions">Optional agent-callable function configuration (reserved for caller parity).</param>
    /// <param name="allowedMessages">Optional allowlist of A2UI message types to retain.</param>
    /// <returns>The combined protocol and catalog schema prompt sections.</returns>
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
    /// Formats a <see cref="JsonNode"/> using compact JSON without spaces (<c>separators=(",", ":")</c>).
    /// </summary>
    /// <param name="node">The JSON node to serialize.</param>
    /// <returns>Compact JSON text, or <c>"null"</c> if <paramref name="node"/> is <c>null</c>.</returns>
    public static string SerializeCompactJson(JsonNode? node) =>
        node is null ? "null" : node.ToJsonString(CompactRelaxedOptions);

    /// <summary>
    /// Formats a <see cref="JsonNode"/> matching Python's default <c>json.dumps(obj)</c> spacing (<c>": "</c> and <c>", "</c>).
    /// </summary>
    /// <param name="node">The JSON node to serialize.</param>
    /// <returns>Formatted JSON text, or <c>"null"</c> if <paramref name="node"/> is <c>null</c>.</returns>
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
