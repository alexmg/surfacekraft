using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

internal sealed class CompileContext
{
    public string Version { get; }
    public bool AtLeastV10 => A2uiVersionExtensions.IsAtLeastVersion(Version, "1.0");
    public string CallKey => AtLeastV10 ? "@call" : "call";
    public string PathKey => AtLeastV10 ? "@path" : "path";
    public List<JsonObject> ExtraComponents { get; set; } = [];
    public int InlineCounter { get; set; }
    public int CallCounter { get; set; }
    public JsonObject? ActiveValuePath { get; set; }
    public HashSet<string> Resolving { get; } = new(StringComparer.Ordinal);
    public HashSet<string> ReferencedVars { get; } = new(StringComparer.Ordinal);
    public HashSet<string> UsedIds { get; set; } = new(StringComparer.Ordinal);
    public bool AllowPending { get; set; }

    public CompileContext(string version, bool allowPending = false)
    {
        Version = version;
        AllowPending = allowPending;
    }
}
