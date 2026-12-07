using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Surface-level metadata envelope carrying validated UAX #31 <c>extensions</c>.</summary>
public sealed class CreateSurfaceMetadata : BuilderBaseModel, ICustomPropertyDeserializer
{
    private Dictionary<string, JsonNode?>? _extensions;

    /// <summary>Initializes a new <see cref="CreateSurfaceMetadata"/> instance.</summary>
    /// <param name="extensions">Optional vendor extension entries keyed by valid UAX #31 Unicode identifiers.</param>
    public CreateSurfaceMetadata(IDictionary<string, JsonNode?>? extensions = null)
    {
        Extensions = extensions is not null
            ? new Dictionary<string, JsonNode?>(extensions, StringComparer.Ordinal)
            : null;
    }

    /// <summary>Optional vendor extension map keyed by valid UAX #31 Unicode identifiers.</summary>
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

    /// <summary>Deserializes and validates a <see cref="CreateSurfaceMetadata"/> instance from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="CreateSurfaceMetadata"/> instance.</returns>
    public static CreateSurfaceMetadata FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CreateSurfaceMetadata>(json, options);
}
