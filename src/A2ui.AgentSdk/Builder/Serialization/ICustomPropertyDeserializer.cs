using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder;

internal interface ICustomPropertyDeserializer
{
    bool TryDeserializeProperty(string inputKey, string wireName, JsonNode? node, BuilderValidationOptions options);
}
