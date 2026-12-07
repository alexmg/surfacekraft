
namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Controls screen reader announcements for dynamic updates (WAI-ARIA <c>aria-live</c>).</summary>
public enum AccessibilityLive
{
    /// <summary>Disables automatic screen reader announcements for dynamic updates (<c>"off"</c>).</summary>
    [BuilderEnumValue("off")] Off,

    /// <summary>Announces updates when the user is idle or at the next graceful opportunity (<c>"polite"</c>).</summary>
    [BuilderEnumValue("polite")] Polite,

    /// <summary>Interrupts immediately to announce urgent updates (<c>"assertive"</c>).</summary>
    [BuilderEnumValue("assertive")] Assertive,
}
