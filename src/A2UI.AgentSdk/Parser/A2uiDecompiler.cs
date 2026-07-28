using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using A2UI.AgentSdk.Core;

namespace A2UI.AgentSdk.Parser;

/// <summary>
/// Converts structured A2UI payloads back to tagged format strings for LLM prompting, debugging, or re-prompting.
/// Mirrors Python's <c>_TransportDecompiler.decompile()</c>.
/// </summary>
public static class A2uiDecompiler
{
    private static readonly JsonSerializerOptions _prettyOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// Converts an A2UI message (JsonObject) back to a tagged format string.
    /// </summary>
    public static string Decompile(JsonObject message) =>
        WrapBlock(JsonSerializer.Serialize(message, _prettyOptions));

    /// <summary>
    /// Converts an A2UI payload array back to a tagged format string.
    /// Each message in the array is pretty-printed and joined with newlines inside tags.
    /// </summary>
    public static string Decompile(JsonArray messages) =>
        WrapBlock(string.Join("\n", messages.Select(m => JsonSerializer.Serialize(m, _prettyOptions))));

    /// <summary>
    /// Converts an A2UI payload (as JsonNode) back to a tagged format string.
    /// Handles both array and single-object inputs gracefully.
    /// </summary>
    public static string Decompile(JsonNode node) =>
        node as JsonArray is not null
            ? Decompile((JsonArray)node)
            : Decompile(node as JsonObject ?? throw new ArgumentException("Node must be JsonObject or JsonArray.", nameof(node)));

    /// <summary>
    /// Converts multiple A2UI messages into a single tagged format string, one per line.
    /// Useful for batching multiple messages in an LLM prompt.
    /// </summary>
    public static string DecompileMany(params JsonObject[] messages) =>
        WrapBlock(string.Join("\n", messages.Select(m => JsonSerializer.Serialize(m, _prettyOptions))));

    private static string WrapBlock(string json)
    {
        var normalizedJson = json.Replace("\r\n", "\n").Trim();
        return $"{A2uiConstants.A2uiOpenTag}\n{normalizedJson}\n{A2uiConstants.A2uiCloseTag}";
    }
}
