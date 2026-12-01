
namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Controls screen reader announcements for dynamic updates (WAI-ARIA <c>aria-live</c>).</summary>
public enum AccessibilityLive
{
    [BuilderEnumValue("off")] Off,
    [BuilderEnumValue("polite")] Polite,
    [BuilderEnumValue("assertive")] Assertive,
}
