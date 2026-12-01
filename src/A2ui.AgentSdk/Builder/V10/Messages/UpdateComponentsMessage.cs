using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 <c>updateComponents</c> wire message envelope.</summary>
public sealed class UpdateComponentsMessage : BuilderBaseModel
{
    internal UpdateComponentsMessage()
    {
        UpdateComponents = null!;
    }

    public UpdateComponentsMessage(UpdateComponents updateComponents, string version = "1.0")
    {
        ArgumentNullException.ThrowIfNull(updateComponents);
        Version = version;
        UpdateComponents = updateComponents;
    }

    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "1.0";

    [BuilderProperty("updateComponents", ValidationAliases = ["update_components"], Required = true, Order = 1)]
    public UpdateComponents UpdateComponents { get; set; }

    public static UpdateComponentsMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateComponentsMessage>(json, options);
}
