using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>A2UI v0.9 <c>updateDataModel</c> wire message envelope.</summary>
public sealed class UpdateDataModelMessage : BuilderBaseModel
{
    internal UpdateDataModelMessage()
    {
        UpdateDataModel = null!;
    }

    /// <summary>Initializes a new <see cref="UpdateDataModelMessage"/> envelope.</summary>
    /// <param name="updateDataModel">The <c>updateDataModel</c> payload.</param>
    /// <param name="version">The A2UI protocol version string; defaults to <c>"v0.9"</c>.</param>
    public UpdateDataModelMessage(UpdateDataModel updateDataModel, string version = "v0.9")
    {
        ArgumentNullException.ThrowIfNull(updateDataModel);
        Version = version;
        UpdateDataModel = updateDataModel;
    }

    /// <summary>The A2UI protocol version identifier.</summary>
    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "v0.9";

    /// <summary>The <c>updateDataModel</c> payload.</summary>
    [BuilderProperty("updateDataModel", ValidationAliases = ["update_data_model"], Required = true, Order = 1)]
    public UpdateDataModel UpdateDataModel { get; set; }

    /// <summary>Deserializes and validates an <see cref="UpdateDataModelMessage"/> from a wire <see cref="JsonObject"/>.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation options; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="UpdateDataModelMessage"/> instance.</returns>
    public static UpdateDataModelMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateDataModelMessage>(json, options);
}
