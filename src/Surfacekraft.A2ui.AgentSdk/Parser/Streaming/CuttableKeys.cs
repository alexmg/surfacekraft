
namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// Keys whose string values can be safely auto-closed (healed) when fragmented in the stream.
/// Structural or atomic keys (e.g., id, surfaceId, path) are NOT cuttable.
/// </summary>
internal static class CuttableKeys
{
    public static readonly HashSet<string> Defaults = new(StringComparer.Ordinal)
    {
        "literalString", "valueString", "label", "hint", "caption", "altText", "text",
    };
}
