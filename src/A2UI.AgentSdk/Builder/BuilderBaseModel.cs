using System.Text.Json;
using System.Text.Json.Nodes;

namespace A2UI.AgentSdk.Builder;

/// <summary>
/// Internal interface implemented by strongly-typed builder union wrappers
/// (e.g., <c>DynamicString</c>, <c>ChildList</c>, <c>IconNameValue</c>).
/// </summary>
internal interface IBuilderValue
{
    JsonNode? ToJsonNode(FlattenContext? context);
    void ScanChildSlots(FlattenContext context);
}

/// <summary>
/// Base class for all A2UI fluent builder models, item models, and components
/// (matches upstream <c>a2ui.builder.core.base_model.BuilderBaseModel</c>).
/// </summary>
public abstract class BuilderBaseModel
{
    /// <summary>
    /// Serializes this model to an inline <see cref="JsonObject"/> using wire property names
    /// and omitting null values. Nested child components remain inline rather than flattened.
    /// </summary>
    public virtual JsonObject ToJsonObject() => SerializeToJson(context: null);

    /// <summary>Serializes this model to a JSON string.</summary>
    public string ToJsonString(bool indented = false) =>
        ToJsonObject().ToJsonString(new JsonSerializerOptions { WriteIndented = indented });

    /// <summary>Validates invariants on this model, throwing <see cref="Exceptions.A2uiValidationError"/> on failure.</summary>
    public virtual void Validate()
    {
    }

    internal virtual JsonObject SerializeToJson(FlattenContext? context) =>
        BuilderSerializer.SerializeModel(this, context);

    internal virtual void ScanChildSlots(FlattenContext context) =>
        BuilderSerializer.ScanModel(this, context);

    /// <summary>
    /// Parses and validates a builder model of type <typeparamref name="T"/> from a wire <see cref="JsonObject"/>.
    /// Rejects unknown extra properties and missing required properties; open-enum handling is controlled by
    /// <paramref name="options"/>.
    /// </summary>
    public static T FromJson<T>(JsonObject json, BuilderValidationOptions? options = null)
        where T : BuilderBaseModel =>
        (T)BuilderSerializer.DeserializeModel(typeof(T), json, options ?? BuilderValidationOptions.Strict);
}
