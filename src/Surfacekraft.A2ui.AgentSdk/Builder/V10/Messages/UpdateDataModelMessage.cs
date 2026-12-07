using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 <c>updateDataModel</c> wire message envelope.</summary>
public sealed class UpdateDataModelMessage : BuilderBaseModel
{
    internal UpdateDataModelMessage()
    {
        UpdateDataModel = null!;
    }

    /// <summary>Initializes a new <see cref="UpdateDataModelMessage"/> envelope.</summary>
    /// <param name="updateDataModel">The <c>updateDataModel</c> payload.</param>
    /// <param name="version">The A2UI protocol version string (defaults to <c>"1.0"</c>).</param>
    public UpdateDataModelMessage(UpdateDataModel updateDataModel, string version = "1.0")
    {
        ArgumentNullException.ThrowIfNull(updateDataModel);
        Version = version;
        UpdateDataModel = updateDataModel;
    }

    /// <summary>A2UI protocol version string (defaults to <c>"1.0"</c>).</summary>
    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "1.0";

    /// <summary>The <c>updateDataModel</c> payload.</summary>
    [BuilderProperty("updateDataModel", ValidationAliases = ["update_data_model"], Required = true, Order = 1)]
    public UpdateDataModel UpdateDataModel { get; set; }

    /// <summary>Deserializes and validates an <see cref="UpdateDataModelMessage"/> from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="UpdateDataModelMessage"/> instance.</returns>
    public static UpdateDataModelMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateDataModelMessage>(json, options);
}
