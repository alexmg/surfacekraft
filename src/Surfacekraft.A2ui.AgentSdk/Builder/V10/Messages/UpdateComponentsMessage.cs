using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>A2UI v1.0 <c>updateComponents</c> wire message envelope.</summary>
public sealed class UpdateComponentsMessage : BuilderBaseModel
{
    internal UpdateComponentsMessage()
    {
        UpdateComponents = null!;
    }

    /// <summary>Initializes a new <see cref="UpdateComponentsMessage"/> envelope.</summary>
    /// <param name="updateComponents">The <c>updateComponents</c> payload.</param>
    /// <param name="version">The A2UI protocol version string (defaults to <c>"1.0"</c>).</param>
    public UpdateComponentsMessage(UpdateComponents updateComponents, string version = "1.0")
    {
        ArgumentNullException.ThrowIfNull(updateComponents);
        Version = version;
        UpdateComponents = updateComponents;
    }

    /// <summary>A2UI protocol version string (defaults to <c>"1.0"</c>).</summary>
    [BuilderProperty("version", Order = 0)]
    public string Version { get; set; } = "1.0";

    /// <summary>The <c>updateComponents</c> payload.</summary>
    [BuilderProperty("updateComponents", ValidationAliases = ["update_components"], Required = true, Order = 1)]
    public UpdateComponents UpdateComponents { get; set; }

    /// <summary>Deserializes and validates an <see cref="UpdateComponentsMessage"/> from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="UpdateComponentsMessage"/> instance.</returns>
    public static UpdateComponentsMessage FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<UpdateComponentsMessage>(json, options);
}
