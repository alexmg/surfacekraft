using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>
/// A2UI v1.0 collection template binding repeating <see cref="Template"/> for each item
/// in the data model array at <see cref="Path"/>.
/// </summary>
public sealed class DynamicChildList : BuilderBaseModel
{
    internal DynamicChildList()
    {
        Path = string.Empty;
        Template = null!;
    }

    /// <summary>Initializes a new <see cref="DynamicChildList"/> template binding.</summary>
    /// <param name="path">The JSON Pointer path to the array of item objects in the data model.</param>
    /// <param name="template">The component template repeated for each item in the array.</param>
    public DynamicChildList(string path, Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode template)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(template);
        Path = path;
        Template = template;
    }

    /// <summary>Path to the list of item property objects in the data model.</summary>
    [BuilderProperty("path", ValidationAliases = ["data_model_path", "dataModelPath"], Required = true, Order = 0)]
    public string Path { get; set; }

    /// <summary>Component template instantiated for each item in the list (serialized as <c>componentId</c>).</summary>
    [ChildSlot]
    [BuilderProperty("componentId", ValidationAliases = ["template"], Required = true, Order = 1)]
    public Surfacekraft.A2ui.AgentSdk.Builder.ComponentBuilderNode Template { get; set; }

    /// <summary>Deserializes and validates a <see cref="DynamicChildList"/> from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DynamicChildList"/> instance.</returns>
    public static DynamicChildList FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DynamicChildList>(json, options);
}
