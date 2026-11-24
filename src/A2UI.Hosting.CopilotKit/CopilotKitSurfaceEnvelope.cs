using A2UI.Hosting.AGUI;

namespace A2UI.Hosting.CopilotKit;

/// <summary>
/// CopilotKit Generative UI v2 activity envelope conventions for A2UI surfaces over AG-UI
/// (<c>activityType: "generative-ui-surface"</c>, <c>messageId: "genui:{surfaceId}"</c>,
/// <c>target</c>, and <c>rejected</c> array).
/// </summary>
public static class CopilotKitSurfaceEnvelope
{
    public const string ActivityType = "generative-ui-surface";
    public const string MessageIdPrefix = "genui:";
    public const string DefaultTarget = "chat";

    public static string SurfaceMessageId(string surfaceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        return $"{MessageIdPrefix}{surfaceId}";
    }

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
