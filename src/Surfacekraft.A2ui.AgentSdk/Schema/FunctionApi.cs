using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Describes a function declaration in an <see cref="A2uiCatalog"/>.
/// </summary>
public class FunctionApi
{
    /// <summary>
    /// Initializes a new <see cref="FunctionApi"/> definition.
    /// </summary>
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

    /// <summary>
    /// Gets the function name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the declared return type (defaults to <c>"any"</c>).
    /// </summary>
    public string ReturnType { get; internal set; }

    /// <summary>
    /// Gets the optional JSON schema defining this function and its arguments.
    /// </summary>
    public JsonObject? Schema { get; internal set; }

    /// <summary>
    /// Gets the caller restriction policy (for example <c>"rendererOnly"</c> or <c>"agentOnly"</c>).
    /// </summary>
    public string AllowedCallers { get; internal set; }

    /// <summary>
    /// Gets a value indicating whether calling this function requires explicit user activation.
    /// </summary>
    public bool RequiresUserActivation { get; internal set; }

    /// <summary>
    /// Gets the optional human-readable description of the function.
    /// </summary>
    public string? Description { get; internal set; }

    /// <summary>
    /// Gets a value indicating whether this entry originated as a catalog function definition.
    /// </summary>
    public bool? IsDefinition { get; internal set; }

    /// <summary>
    /// Gets a value indicating whether this function was parsed from a catalog document.
    /// </summary>
    public bool FromDocument { get; internal set; }
}
