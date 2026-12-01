using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Schema;

public class FunctionApi
{
    public FunctionApi(
        string name,
        string? returnType = "any",
        JsonObject? schema = null,
        string? allowedCallers = "rendererOnly",
        bool? requiresUserActivation = false,
        string? description = null,
        bool? isDefinition = null,
        bool fromDocument = false)
    {
        Name = name;
        ReturnType = string.IsNullOrEmpty(returnType) ? "any" : returnType;
        Schema = schema is not null ? (JsonObject)schema.DeepClone() : null;
        AllowedCallers = string.IsNullOrEmpty(allowedCallers) ? "rendererOnly" : allowedCallers;
        RequiresUserActivation = requiresUserActivation ?? false;
        Description = description;
        IsDefinition = isDefinition;
        FromDocument = fromDocument;
    }

    public string Name { get; }
    public string ReturnType { get; internal set; }
    public JsonObject? Schema { get; internal set; }
    public string AllowedCallers { get; internal set; }
    public bool RequiresUserActivation { get; internal set; }
    public string? Description { get; internal set; }
    public bool? IsDefinition { get; internal set; }
    public bool FromDocument { get; internal set; }
}
