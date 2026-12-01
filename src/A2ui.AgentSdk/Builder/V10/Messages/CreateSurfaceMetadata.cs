using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Surface-level metadata envelope carrying validated UAX #31 <c>extensions</c>.</summary>
public sealed class CreateSurfaceMetadata : BuilderBaseModel, ICustomPropertyDeserializer
{
    private Dictionary<string, JsonNode?>? _extensions;

    public CreateSurfaceMetadata(IDictionary<string, JsonNode?>? extensions = null)
    {
        Extensions = extensions is not null
            ? new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal)
            : null;
    }

    [BuilderProperty("extensions", Order = 0)]
    public Dictionary<string, JsonNode?>? Extensions
    {
        get => _extensions;
        set => _extensions = ComponentBuilderNode.ValidateAndCloneExtensions(value);
    }

    bool ICustomPropertyDeserializer.TryDeserializeProperty(
        string inputKey,
        string wireName,
        JsonNode? node,
        BuilderValidationOptions options)
    {
        if (string.Equals(wireName, "extensions", StringComparison.Ordinal))
        {
            if (node is null)
            {
                _extensions = null;
                return true;
            }

            if (node is not JsonObject extObj)
            {
                throw new A2uiValidationError("Expected JSON object for 'extensions'.");
            }

            _extensions = ComponentBuilderNode.JsonObjectToExtensions(extObj);
            return true;
        }

        return false;
    }

    public static CreateSurfaceMetadata FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CreateSurfaceMetadata>(json, options);
}
