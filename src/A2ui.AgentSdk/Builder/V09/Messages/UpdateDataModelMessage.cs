using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 <c>updateDataModel</c> wire message envelope.</summary>
public sealed class UpdateDataModelMessage : BuilderBaseModel
{
    internal UpdateDataModelMessage()
    {
        UpdateDataModel = null!;
    }

    public UpdateDataModelMessage(UpdateDataModel updateDataModel, string version = "v0.9")
    {
        ArgumentNullException.ThrowIfNull(updateDataModel);
        Version = version;
        UpdateDataModel = updateDataModel;
    }

    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "v0.9";

    [BuilderProperty("updateDataModel", ValidationAliases = ["update_data_model"], Required = true, Order = 1)]
    public UpdateDataModel UpdateDataModel { get; set; }

    public static UpdateDataModelMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateDataModelMessage>(json, options);
}
