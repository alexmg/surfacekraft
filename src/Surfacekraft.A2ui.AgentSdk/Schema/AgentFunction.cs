using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// A catalog function declaration bound to an agent-side execution handler.
/// </summary>
public sealed class AgentFunction : FunctionApi
{
    private readonly AgentFunctionAsyncHandler _handler;

    /// <summary>
    /// Initializes a new <see cref="AgentFunction"/> with an asynchronous handler.
    /// </summary>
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

    /// <summary>
    /// Initializes a new <see cref="AgentFunction"/> with a synchronous argument-only handler.
    /// </summary>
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

    /// <summary>
    /// Initializes a new <see cref="AgentFunction"/> with a synchronous context-aware handler.
    /// </summary>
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

    /// <summary>
    /// Gets the underlying asynchronous handler delegate.
    /// </summary>
    public AgentFunctionAsyncHandler Handler => _handler;

    /// <summary>
    /// Gets the original catalog <see cref="FunctionApi"/> declaration this function was bound from, if any.
    /// </summary>
    public FunctionApi? Declaration { get; private set; }

    /// <summary>
    /// Invokes the agent function handler asynchronously with the supplied arguments and context.
    /// </summary>
    public Task<JsonNode?> InvokeAsync(
        JsonObject args,
        AgentFunctionContext context,
        CancellationToken cancellationToken = default) =>
        _handler(args, context, cancellationToken);

    /// <summary>
    /// Returns a new <see cref="AgentFunction"/> preserving the declaration metadata while binding <paramref name="handler"/>.
    /// </summary>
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

    /// <summary>
    /// Binds an asynchronous handler to an existing catalog <see cref="FunctionApi"/> declaration.
    /// </summary>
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

    /// <summary>
    /// Binds a synchronous handler to an existing catalog <see cref="FunctionApi"/> declaration.
    /// </summary>
    public static AgentFunction FromApi(FunctionApi api, Func<JsonObject, JsonNode?> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromApi(api, (args, _, _) => Task.FromResult(handler(args)));
    }

    /// <summary>
    /// Binds a synchronous context-aware handler to an existing catalog <see cref="FunctionApi"/> declaration.
    /// </summary>
    public static AgentFunction FromApi(FunctionApi api, Func<JsonObject, AgentFunctionContext, JsonNode?> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromApi(api, (args, ctx, _) => Task.FromResult(handler(args, ctx)));
    }
}
