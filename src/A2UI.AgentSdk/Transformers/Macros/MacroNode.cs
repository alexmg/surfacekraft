using System.Text.Json.Nodes;

namespace A2UI.AgentSdk.Transformers.Macros;

/// <summary>
/// A lightweight hierarchical component AST node returned by an A2UI macro expansion
/// and flattened into wire-format A2UI components by <see cref="MacroFlattener"/>.
/// </summary>
public class MacroNode
{
    public MacroNode(
        string component,
        IDictionary<string, object?>? properties = null,
        string? id = null,
        string? catalogId = null,
        MacroVersionFamily? protocolFamily = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(component);
        Component = component;
        Id = id;
        CatalogId = catalogId;
        ProtocolFamily = protocolFamily;
        Properties = properties is not null
            ? new Dictionary<string, object?>(properties, StringComparer.Ordinal)
            : new Dictionary<string, object?>(StringComparer.Ordinal);
    }

    /// <summary>The A2UI component type name (e.g., <c>Card</c>, <c>Row</c>, <c>Text</c>).</summary>
    public string Component { get; }

    /// <summary>Optional author-supplied preferred component ID (namespaced under the macro root during flattening).</summary>
    public string? Id { get; set; }

    /// <summary>Optional explicit catalog URI stamped onto this component in v1.0 multi-catalog surfaces.</summary>
    public string? CatalogId { get; set; }

    /// <summary>Optional protocol family tag for validating single-version macro trees.</summary>
    public MacroVersionFamily? ProtocolFamily { get; set; }

    /// <summary>Component properties (primitives, <see cref="JsonNode"/>, nested <see cref="MacroNode"/>, <see cref="MacroComponentRef"/>, lists, etc.).</summary>
    public Dictionary<string, object?> Properties { get; }

    /// <summary>Optional accessibility envelope object emitted on this component.</summary>
    public JsonObject? Accessibility { get; set; }

    /// <summary>Optional checks envelope array emitted on this component.</summary>
    public JsonArray? Checks { get; set; }

    /// <summary>Optional metadata envelope object (v1.0 only, e.g. <c>{ "extensions": { ... } }</c>).</summary>
    public JsonObject? Metadata { get; set; }

    /// <summary>Convenience factory for creating a <see cref="MacroNode"/>.</summary>
    public static MacroNode Create(
        string component,
        IDictionary<string, object?>? properties = null,
        string? id = null,
        string? catalogId = null,
        MacroVersionFamily? protocolFamily = null,
        JsonObject? accessibility = null,
        JsonArray? checks = null,
        JsonObject? metadata = null,
        JsonObject? extensions = null)
    {
        var resolvedMetadata = metadata;
        if (extensions is not null)
        {
            resolvedMetadata = resolvedMetadata is not null
                ? (JsonObject)resolvedMetadata.DeepClone()
                : new JsonObject();
            resolvedMetadata["extensions"] = extensions.DeepClone();
        }

        return new MacroNode(component, properties, id, catalogId, protocolFamily)
        {
            Accessibility = accessibility,
            Checks = checks,
            Metadata = resolvedMetadata,
        };
    }

    /// <summary>Creates a slot-boundary reference to an existing surface component ID.</summary>
    public static MacroComponentRef Ref(string id) => new(id);

    /// <summary>Sets a property fluently and returns this node.</summary>
    public MacroNode With(string key, object? value)
    {
        Properties[key] = value;
        return this;
    }

    /// <summary>Sets <see cref="CatalogId"/> fluently and returns this node.</summary>
    public MacroNode WithCatalog(string? catalogId)
    {
        CatalogId = catalogId;
        return this;
    }

    /// <summary>Sets <see cref="Id"/> fluently and returns this node.</summary>
    public MacroNode WithId(string? id)
    {
        Id = id;
        return this;
    }
}

/// <summary>
/// Sentinel representing an external component already on the surface (slot boundary).
/// Flattening emits only its string <see cref="MacroNode.Id"/> and never redefines or namespaces it.
/// </summary>
public sealed class MacroComponentRef : MacroNode
{
    public MacroComponentRef(string id)
        : base("__ref__", id: id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
    }
}

/// <summary>
/// Represents an A2UI dynamic child list template binding:
/// <c>{ "path": "...", "componentId": "..." }</c> in v1.0 or <c>{ "path": "...", "template": "..." }</c> in v0.9.
/// </summary>
public sealed record MacroDynamicChildList(
    string Path,
    MacroNode Template,
    MacroVersionFamily? ProtocolFamily = null);

/// <summary>
/// Represents an A2UI data binding (<c>{ "@path": "..." }</c> in v1.0 or <c>{ "path": "..." }</c> in v0.9).
/// </summary>
public sealed record MacroDataBinding(
    string Path,
    MacroVersionFamily? ProtocolFamily = null)
{
    public JsonObject ToJson(bool useV10) =>
        new()
        {
            [useV10 ? "@path" : "path"] = Path,
        };
}

/// <summary>
/// Represents an A2UI function call expression (<c>{ "@call": "...", "args": {...} }</c> in v1.0 or <c>{ "call": "...", ... }</c> in v0.9).
/// </summary>
public sealed record MacroFunctionCall(
    string Call,
    JsonObject? Args = null,
    string? ReturnType = null,
    string? CatalogId = null,
    MacroVersionFamily? ProtocolFamily = null)
{
    public JsonObject ToJson(bool useV10)
    {
        var obj = new JsonObject
        {
            [useV10 ? "@call" : "call"] = Call,
        };
        if (Args is not null)
        {
            obj["args"] = Args.DeepClone();
        }
        if (!string.IsNullOrEmpty(ReturnType))
        {
            obj["returnType"] = ReturnType;
        }
        if (!string.IsNullOrEmpty(CatalogId))
        {
            obj["catalogId"] = CatalogId;
        }
        return obj;
    }
}

/// <summary>Represents an A2UI action event (<c>name</c>, optional <c>userMessage</c>, optional <c>context</c>).</summary>
public sealed record MacroActionEvent(
    string Name,
    JsonObject? Context = null,
    string? UserMessage = null,
    MacroVersionFamily? ProtocolFamily = null)
{
    public JsonObject ToJson()
    {
        var obj = new JsonObject
        {
            ["name"] = Name,
        };
        if (UserMessage is not null)
        {
            obj["userMessage"] = UserMessage;
        }
        if (Context is not null)
        {
            obj["context"] = Context.DeepClone();
        }
        return obj;
    }
}

/// <summary>Represents an A2UI action (either an <see cref="Event"/> or a <see cref="FunctionCall"/>).</summary>
public sealed record MacroAction(
    MacroActionEvent? Event = null,
    MacroFunctionCall? FunctionCall = null,
    MacroVersionFamily? ProtocolFamily = null)
{
    public static MacroAction FromEvent(string name, JsonObject? context = null, string? userMessage = null, MacroVersionFamily? family = null) =>
        new(Event: new MacroActionEvent(name, context, userMessage, family), ProtocolFamily: family);

    public static MacroAction FromFunctionCall(MacroFunctionCall call, MacroVersionFamily? family = null) =>
        new(FunctionCall: call, ProtocolFamily: family ?? call.ProtocolFamily);

    public JsonObject ToJson(bool useV10)
    {
        if (Event is not null)
        {
            return new JsonObject { ["event"] = Event.ToJson() };
        }
        if (FunctionCall is not null)
        {
            return new JsonObject { ["functionCall"] = FunctionCall.ToJson(useV10) };
        }
        return new JsonObject();
    }
}
