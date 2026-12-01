using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder;

internal interface ICustomPropertySerializer
{
    bool TrySerializeProperty(string wireName, object value, FlattenContext? context, out JsonNode? node);
}
