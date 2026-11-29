using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Schema;

public class ComponentApi
{
    public ComponentApi(
        string name,
        JsonObject schema,
        IReadOnlyList<string>? allowedParents = null,
        IReadOnlyList<string>? allowedChildren = null,
        bool fromDocument = false,
        JsonObject? metadata = null)
    {
        Name = name;
        Schema = (JsonObject)schema.DeepClone();
        AllowedParents = allowedParents?.ToArray();
        AllowedChildren = allowedChildren?.ToArray();
        FromDocument = fromDocument;
        Metadata = metadata is not null ? (JsonObject)metadata.DeepClone() : null;
    }

    public string Name { get; }
    public JsonObject Schema { get; }
    public IReadOnlyList<string>? AllowedParents { get; }
    public IReadOnlyList<string>? AllowedChildren { get; }
    public bool FromDocument { get; }
    public JsonObject? Metadata { get; }
    public string CompType => Name;
    public string? Description =>
        Schema.TryGetPropertyValue("description", out var descNode) &&
        descNode is JsonValue val &&
        val.TryGetValue<string>(out var desc)
            ? desc
            : null;
}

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

public sealed record AgentFunctionContext(
    string CatalogId,
    string SurfaceId,
    string FunctionCallId);

public delegate Task<JsonNode?> AgentFunctionAsyncHandler(
    JsonObject args,
    AgentFunctionContext context,
    CancellationToken cancellationToken = default);

public sealed class AgentFunction : FunctionApi
{
    private readonly AgentFunctionAsyncHandler _handler;

    public AgentFunction(
        string name,
        AgentFunctionAsyncHandler handler,
        string? returnType = "any",
        JsonObject? schema = null,
        bool? requiresUserActivation = false,
        string? description = null)
        : base(
            name: name,
            returnType: returnType,
            schema: schema,
            allowedCallers: "rendererOnly",
            requiresUserActivation: requiresUserActivation,
            description: description)
    {
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
    }

    public AgentFunction(
        string name,
        Func<JsonObject, JsonNode?> handler,
        string? returnType = "any",
        JsonObject? schema = null,
        bool? requiresUserActivation = false,
        string? description = null)
        : this(
            name,
            (args, _, _) =>
            {
                ArgumentNullException.ThrowIfNull(handler);
                return Task.FromResult(handler(args));
            },
            returnType,
            schema,
            requiresUserActivation,
            description)
    {
        ArgumentNullException.ThrowIfNull(handler);
    }

    public AgentFunction(
        string name,
        Func<JsonObject, AgentFunctionContext, JsonNode?> handler,
        string? returnType = "any",
        JsonObject? schema = null,
        bool? requiresUserActivation = false,
        string? description = null)
        : this(
            name,
            (args, ctx, _) =>
            {
                ArgumentNullException.ThrowIfNull(handler);
                return Task.FromResult(handler(args, ctx));
            },
            returnType,
            schema,
            requiresUserActivation,
            description)
    {
        ArgumentNullException.ThrowIfNull(handler);
    }

    public AgentFunctionAsyncHandler Handler => _handler;
    public FunctionApi? Declaration { get; private set; }

    public Task<JsonNode?> InvokeAsync(
        JsonObject args,
        AgentFunctionContext context,
        CancellationToken cancellationToken = default) =>
        _handler(args, context, cancellationToken);

    public AgentFunction WithHandler(AgentFunctionAsyncHandler handler)
    {
        if (Declaration is not null)
        {
            return FromApi(Declaration, handler);
        }

        var rebound = new AgentFunction(
            Name,
            handler,
            ReturnType,
            Schema,
            RequiresUserActivation,
            Description)
        {
            AllowedCallers = AllowedCallers,
            IsDefinition = IsDefinition,
            FromDocument = FromDocument,
        };
        return rebound;
    }

    public static AgentFunction FromApi(FunctionApi api, AgentFunctionAsyncHandler handler)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(handler);

        if (api is AgentFunction)
        {
            throw new ArgumentException(
                $"'{api.Name}' is already an agent function; build from the catalog entry it declares instead.",
                nameof(api));
        }

        if (api.AllowedCallers == "agentOnly")
        {
            throw new A2uiCatalogError(
                $"Function '{api.Name}' is agentOnly, so renderers never call it and it can't be an agent function.");
        }

        if (api.RequiresUserActivation && api.AllowedCallers != "rendererOnly")
        {
            throw new A2uiCatalogError(
                $"Function '{api.Name}' requires user activation but is {api.AllowedCallers}; a v1.0 catalog allows requiresUserActivation only on rendererOnly functions.");
        }

        return new AgentFunction(
            api.Name,
            handler,
            api.ReturnType,
            api.Schema,
            api.RequiresUserActivation,
            api.Description)
        {
            AllowedCallers = api.AllowedCallers,
            IsDefinition = api.IsDefinition,
            FromDocument = api.FromDocument,
            Declaration = api,
        };
    }

    public static AgentFunction FromApi(FunctionApi api, Func<JsonObject, JsonNode?> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromApi(api, (args, _, _) => Task.FromResult(handler(args)));
    }

    public static AgentFunction FromApi(FunctionApi api, Func<JsonObject, AgentFunctionContext, JsonNode?> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromApi(api, (args, ctx, _) => Task.FromResult(handler(args, ctx)));
    }
}
