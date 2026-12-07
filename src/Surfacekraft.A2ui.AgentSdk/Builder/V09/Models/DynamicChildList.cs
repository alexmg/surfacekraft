using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>
/// A2UI v0.9 collection template binding repeating <see cref="Template"/> for each item
/// in the data model array at <see cref="Path"/>. Serializes to
/// <c>{"path": "...", "componentId": "..."}</c> during flattening.
/// </summary>
public sealed class DynamicChildList : BuilderBaseModel
{
    internal DynamicChildList()
    {
        Path = string.Empty;
        Template = null!;
    }

    /// <summary>Initializes a new <see cref="DynamicChildList"/> template binding.</summary>
    /// <param name="path">The path to the list of item data objects in the data model.</param>
    /// <param name="template">The component template instantiated for each item in the list.</param>
    public DynamicChildList(string path, ComponentBuilderNode template)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(template);
        Path = path;
        Template = template;
    }

    /// <summary>The path to the list of component property objects in the data model.</summary>
    [BuilderProperty("path", ValidationAliases = ["data_model_path", "dataModelPath"], Required = true, Order = 0)]
    public string Path { get; set; }

    /// <summary>The component template repeated for each item at <see cref="Path"/>.</summary>
    [ChildSlot]
    [BuilderProperty("componentId", ValidationAliases = ["template"], Required = true, Order = 1)]
    public ComponentBuilderNode Template { get; set; }

    /// <summary>Deserializes and validates a <see cref="DynamicChildList"/> from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DynamicChildList"/> instance.</returns>
    public static DynamicChildList FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DynamicChildList>(json, options);
}
