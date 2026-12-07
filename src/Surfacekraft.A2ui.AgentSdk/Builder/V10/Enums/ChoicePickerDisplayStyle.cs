namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Display style for options in a <see cref="ChoicePicker"/> component.</summary>
public enum ChoicePickerDisplayStyle
{
    /// <summary>Displays options as checkboxes or radio-style controls (<c>"checkbox"</c>).</summary>
    [BuilderEnumValue("checkbox")] Checkbox,

    /// <summary>Displays options as selectable chips (<c>"chips"</c>).</summary>
    [BuilderEnumValue("chips")] Chips,
}
