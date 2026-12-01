using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 <c>createSurface</c> wire message envelope.</summary>
public sealed class CreateSurfaceMessage : BuilderBaseModel
{
    internal CreateSurfaceMessage()
    {
        CreateSurface = null!;
    }

    public CreateSurfaceMessage(CreateSurface createSurface, string version = "1.0")
    {
        ArgumentNullException.ThrowIfNull(createSurface);
        Version = version;
        CreateSurface = createSurface;
    }

    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "1.0";

    [BuilderProperty("createSurface", ValidationAliases = ["create_surface"], Required = true, Order = 1)]
    public CreateSurface CreateSurface { get; set; }

    public static CreateSurfaceMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<CreateSurfaceMessage>(json, options);
}
