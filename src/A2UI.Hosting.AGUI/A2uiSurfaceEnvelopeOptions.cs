namespace A2UI.Hosting.AGUI;

/// <summary>
/// Configures how A2UI surfaces are wrapped in AG-UI <c>ACTIVITY_SNAPSHOT</c> and
/// <c>ACTIVITY_DELTA</c> events.
/// </summary>
public sealed class A2uiSurfaceEnvelopeOptions
{
    public const string DefaultProtocolVersion = "1.0";
    public const string DefaultActivityType = "a2ui-surface";
    public const string DefaultMessageIdPrefix = "a2ui:";

    public static A2uiSurfaceEnvelopeOptions Default { get; } = new();

    /// <summary>A2UI protocol version written onto operations (default <c>"1.0"</c>).</summary>
    public string ProtocolVersion { get; set; } = DefaultProtocolVersion;

    /// <summary>AG-UI <c>activityType</c> identifier for surface activity messages.</summary>
    public string ActivityType { get; set; } = DefaultActivityType;

    /// <summary>Prefix prepended to <c>surfaceId</c> to form AG-UI activity <c>messageId</c> values.</summary>
    public string MessageIdPrefix { get; set; } = DefaultMessageIdPrefix;

    /// <summary>Optional target hint written into the initial surface snapshot content (omitted when <c>null</c>).</summary>
    public string? Target { get; set; }

    /// <summary>
    /// When <c>true</c>, includes an empty <c>rejected</c> array on initial surface snapshots and resets
    /// <c>/rejected</c> when reopening a surface.
    /// </summary>
    public bool IncludeRejectedArray { get; set; }

    public string FormatMessageId(string surfaceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        return string.IsNullOrEmpty(MessageIdPrefix) ? surfaceId : $"{MessageIdPrefix}{surfaceId}";
    }

    public A2uiSurfaceEnvelopeOptions Clone() => new()
    {
        ProtocolVersion = ProtocolVersion,
        ActivityType = ActivityType,
        MessageIdPrefix = MessageIdPrefix,
        Target = Target,
        IncludeRejectedArray = IncludeRejectedArray,
    };
}
