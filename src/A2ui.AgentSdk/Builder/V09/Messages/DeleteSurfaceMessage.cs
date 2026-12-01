using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 <c>deleteSurface</c> wire message envelope.</summary>
public sealed class DeleteSurfaceMessage : BuilderBaseModel
{
    internal DeleteSurfaceMessage()
    {
        DeleteSurface = null!;
    }

    public DeleteSurfaceMessage(DeleteSurface deleteSurface, string version = "v0.9")
    {
        ArgumentNullException.ThrowIfNull(deleteSurface);
        Version = version;
        DeleteSurface = deleteSurface;
    }

    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "v0.9";

    [BuilderProperty("deleteSurface", ValidationAliases = ["delete_surface"], Required = true, Order = 1)]
    public DeleteSurface DeleteSurface { get; set; }

    public static DeleteSurfaceMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DeleteSurfaceMessage>(json, options);
}
