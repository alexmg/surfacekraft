using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 <c>deleteSurface</c> wire message envelope.</summary>
public sealed class DeleteSurfaceMessage : BuilderBaseModel
{
    internal DeleteSurfaceMessage()
    {
        DeleteSurface = null!;
    }

    public DeleteSurfaceMessage(DeleteSurface deleteSurface, string version = "1.0")
    {
        ArgumentNullException.ThrowIfNull(deleteSurface);
        Version = version;
        DeleteSurface = deleteSurface;
    }

    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "1.0";

    [BuilderProperty("deleteSurface", ValidationAliases = ["delete_surface"], Required = true, Order = 1)]
    public DeleteSurface DeleteSurface { get; set; }

    public static DeleteSurfaceMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DeleteSurfaceMessage>(json, options);
}
