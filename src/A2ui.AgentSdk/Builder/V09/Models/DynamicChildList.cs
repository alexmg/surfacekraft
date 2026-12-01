using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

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

    public DynamicChildList(string path, ComponentBuilderNode template)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(template);
        Path = path;
        Template = template;
    }

    [BuilderProperty("path", ValidationAliases = ["data_model_path", "dataModelPath"], Required = true, Order = 0)]
    public string Path { get; set; }

    [ChildSlot]
    [BuilderProperty("componentId", ValidationAliases = ["template"], Required = true, Order = 1)]
    public ComponentBuilderNode Template { get; set; }

    public static DynamicChildList FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DynamicChildList>(json, options);
}
