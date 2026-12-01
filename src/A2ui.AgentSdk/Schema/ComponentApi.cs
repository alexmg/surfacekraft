using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Schema;

public class ComponentApi
{
    public ComponentApi(
        string name,
        JsonObject schema,
        IReadOnlyList<string>? allowedParents = null,
        IReadOnlyList<string>? allowedChildren = null,
        bool fromDocument = false,
        JsonObject? metadata = null)
    {
        Name = name;
        Schema = (JsonObject)schema.DeepClone();
        AllowedParents = allowedParents?.ToArray();
        AllowedChildren = allowedChildren?.ToArray();
        FromDocument = fromDocument;
        Metadata = metadata is not null ? (JsonObject)metadata.DeepClone() : null;
    }

    public string Name { get; }
    public JsonObject Schema { get; }
    public IReadOnlyList<string>? AllowedParents { get; }
    public IReadOnlyList<string>? AllowedChildren { get; }
    public bool FromDocument { get; }
    public JsonObject? Metadata { get; }
    public string CompType => Name;
    public string? Description =>
        Schema.TryGetPropertyValue("description", out var descNode) &&
        descNode is JsonValue val &&
        val.TryGetValue<string>(out var desc)
            ? desc
            : null;
}
