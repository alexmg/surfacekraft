using Surfacekraft.A2ui.Hosting.AgUi;

namespace Surfacekraft.A2ui.Hosting.CopilotKit;

/// <summary>
/// CopilotKit Generative UI v2 activity envelope conventions for A2UI surfaces over AG-UI
/// (<c>activityType: "generative-ui-surface"</c>, <c>messageId: "genui:{surfaceId}"</c>,
/// <c>target</c>, and <c>rejected</c> array).
/// </summary>
public static class CopilotKitSurfaceEnvelope
{
    /// <summary>AG-UI activity type used by CopilotKit Generative UI v2 surfaces.</summary>
    public const string ActivityType = "generative-ui-surface";

    /// <summary>Prefix prepended to surface IDs to form AG-UI activity message IDs.</summary>
    public const string MessageIdPrefix = "genui:";

    /// <summary>Default CopilotKit target slot for emitted surfaces.</summary>
    public const string DefaultTarget = "chat";

    /// <summary>
    /// Formats the CopilotKit AG-UI activity <c>messageId</c> for <paramref name="surfaceId"/>.
    /// </summary>
    public static string SurfaceMessageId(string surfaceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        return $"{MessageIdPrefix}{surfaceId}";
    }

    /// <summary>
    /// Creates an <see cref="A2uiSurfaceEnvelopeOptions"/> configured with CopilotKit Generative UI v2 conventions.
    /// </summary>
    public static A2uiSurfaceEnvelopeOptions CreateOptions(
        string target = DefaultTarget,
        string protocolVersion = A2uiSurfaceEnvelopeOptions.DefaultProtocolVersion) => new()
    {
        ProtocolVersion = protocolVersion,
        ActivityType = ActivityType,
        MessageIdPrefix = MessageIdPrefix,
        Target = target,
        IncludeRejectedArray = true,
    };
}
