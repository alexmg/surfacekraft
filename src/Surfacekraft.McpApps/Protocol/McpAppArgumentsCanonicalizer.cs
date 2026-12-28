using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Surfacekraft.McpApps;

/// <summary>
/// Produces deterministic canonical JSON hashes for MCP tool arguments so server-issued confirmation
/// tokens are cryptographically bound to the exact arguments approved by the user.
/// </summary>
public static class McpAppArgumentsCanonicalizer
{
    /// <summary>
    /// Computes a lowercase hexadecimal SHA-256 digest of <paramref name="arguments"/> after recursively
    /// sorting all JSON object property names using ordinal comparison.
    /// </summary>
    public static string ComputeHash(JsonObject? arguments)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            WriteCanonicalNode(writer, arguments ?? new JsonObject());
        }

        var hash = SHA256.HashData(stream.GetBuffer().AsSpan(0, (int)stream.Length));
        return Convert.ToHexStringLower(hash);
    }

    private static void WriteCanonicalNode(Utf8JsonWriter writer, JsonNode? node)
    {
        switch (node)
        {
            case null:
                writer.WriteNullValue();
                break;

            case JsonObject obj:
                writer.WriteStartObject();
                var sorted = new List<KeyValuePair<string, JsonNode?>>(obj.Count);
                foreach (var kv in obj)
                {
                    sorted.Add(kv);
                }

                sorted.Sort(static (a, b) => StringComparer.Ordinal.Compare(a.Key, b.Key));
                foreach (var (key, value) in sorted)
                {
                    writer.WritePropertyName(key);
                    WriteCanonicalNode(writer, value);
                }

                writer.WriteEndObject();
                break;

            case JsonArray arr:
                writer.WriteStartArray();
                foreach (var item in arr)
                {
                    WriteCanonicalNode(writer, item);
                }

                writer.WriteEndArray();
                break;

            default:
                node.WriteTo(writer);
                break;
        }
    }
}
