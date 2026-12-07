namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Configures how A2UI surfaces are wrapped in AG-UI <c>ACTIVITY_SNAPSHOT</c> and
/// <c>ACTIVITY_DELTA</c> events.
/// </summary>
public sealed class A2uiSurfaceEnvelopeOptions
{
    /// <summary>Default A2UI protocol version (<c>"1.0"</c>).</summary>
    public const string DefaultProtocolVersion = "1.0";

    /// <summary>Default AG-UI activity type (<c>"a2ui-surface"</c>).</summary>
    public const string DefaultActivityType = "a2ui-surface";

    /// <summary>Default AG-UI activity message ID prefix (<c>"a2ui:"</c>).</summary>
    public const string DefaultMessageIdPrefix = "a2ui:";

    /// <summary>Default JSON property name for operations arrays (<c>"operations"</c>).</summary>
    public const string DefaultOperationsPropertyName = "operations";

    /// <summary>Gets the shared default <see cref="A2uiSurfaceEnvelopeOptions"/> instance.</summary>
    public static A2uiSurfaceEnvelopeOptions Default { get; } = new();

    /// <summary>A2UI protocol version written onto operations (default <c>"1.0"</c>).</summary>
    public string ProtocolVersion { get; set; } = DefaultProtocolVersion;

    /// <summary>AG-UI <c>activityType</c> identifier for surface activity messages.</summary>
    public string ActivityType { get; set; } = DefaultActivityType;

    /// <summary>Prefix prepended to <c>surfaceId</c> to form AG-UI activity <c>messageId</c> values.</summary>
    public string MessageIdPrefix { get; set; } = DefaultMessageIdPrefix;

    /// <summary>
    /// JSON property name on surface activity content holding the A2UI operations array
    /// (default <c>"operations"</c>; set to <c>"a2ui_operations"</c> for upstream <c>@ag-ui/a2ui-middleware</c> compatibility).
    /// </summary>
    public string OperationsPropertyName { get; set; } = DefaultOperationsPropertyName;

    /// <summary>Optional target hint written into the initial surface snapshot content (omitted when <c>null</c>).</summary>
    public string? Target { get; set; }

    /// <summary>
    /// When <c>true</c>, includes an empty <c>rejected</c> array on initial surface snapshots and resets
    /// <c>/rejected</c> when reopening a surface.
    /// </summary>
    public bool IncludeRejectedArray { get; set; }

    /// <summary>Formats the AG-UI activity <c>messageId</c> for <paramref name="surfaceId"/>.</summary>
    public string FormatMessageId(string surfaceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        return string.IsNullOrEmpty(MessageIdPrefix) ? surfaceId : $"{MessageIdPrefix}{surfaceId}";
    }

    /// <summary>Formats the RFC 6902 JSON Patch append path for the configured operations property.</summary>
    public string FormatOperationsAppendPath()
    {
        var prop = ResolveOperationsPropertyName()
            .Replace("~", "~0", StringComparison.Ordinal)
            .Replace("/", "~1", StringComparison.Ordinal);
        return $"/{prop}/-";
    }

    internal string ResolveOperationsPropertyName()
    {
        if (string.IsNullOrWhiteSpace(OperationsPropertyName))
        {
            throw new InvalidOperationException($"{nameof(OperationsPropertyName)} cannot be null or whitespace.");
        }

        return OperationsPropertyName;
    }

    /// <summary>Returns a shallow copy of this <see cref="A2uiSurfaceEnvelopeOptions"/> instance.</summary>
    public A2uiSurfaceEnvelopeOptions Clone() => new()
    {
        ProtocolVersion = ProtocolVersion,
        ActivityType = ActivityType,
        MessageIdPrefix = MessageIdPrefix,
        OperationsPropertyName = OperationsPropertyName,
        Target = Target,
        IncludeRejectedArray = IncludeRejectedArray,
    };
}
