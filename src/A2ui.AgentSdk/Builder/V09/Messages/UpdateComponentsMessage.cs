using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 <c>updateComponents</c> wire message envelope.</summary>
public sealed class UpdateComponentsMessage : BuilderBaseModel
{
    internal UpdateComponentsMessage()
    {
        UpdateComponents = null!;
    }

    public UpdateComponentsMessage(UpdateComponents updateComponents, string version = "v0.9")
    {
        ArgumentNullException.ThrowIfNull(updateComponents);
        Version = version;
        UpdateComponents = updateComponents;
    }

    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "v0.9";

    [BuilderProperty("updateComponents", ValidationAliases = ["update_components"], Required = true, Order = 1)]
    public UpdateComponents UpdateComponents { get; set; }

    public static UpdateComponentsMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateComponentsMessage>(json, options);
}
