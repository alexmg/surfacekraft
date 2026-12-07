using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 <c>createSurface</c> wire message envelope.</summary>
public sealed class CreateSurfaceMessage : BuilderBaseModel
{
    internal CreateSurfaceMessage()
    {
        CreateSurface = null!;
    }

    /// <summary>Initializes a new <see cref="CreateSurfaceMessage"/> envelope.</summary>
    /// <param name="createSurface">The <c>createSurface</c> payload.</param>
    /// <param name="version">The A2UI protocol version string; defaults to <c>"v0.9"</c>.</param>
    public CreateSurfaceMessage(CreateSurface createSurface, string version = "v0.9")
    {
        ArgumentNullException.ThrowIfNull(createSurface);
        Version = version;
        CreateSurface = createSurface;
    }

    /// <summary>The A2UI protocol version identifier.</summary>
    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "v0.9";

    /// <summary>The <c>createSurface</c> payload.</summary>
    [BuilderProperty("createSurface", ValidationAliases = ["create_surface"], Required = true, Order = 1)]
    public CreateSurface CreateSurface { get; set; }

    /// <summary>Deserializes and validates a <see cref="CreateSurfaceMessage"/> from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="CreateSurfaceMessage"/> instance.</returns>
    public static CreateSurfaceMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CreateSurfaceMessage>(json, options);
}
