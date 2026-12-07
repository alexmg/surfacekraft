namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Display style for a <see cref="ChoicePicker"/> component.</summary>
public enum ChoicePickerDisplayStyle
{
    /// <summary>Displays options as checkboxes or radio controls.</summary>
    [BuilderEnumValue("checkbox")] Checkbox,
    /// <summary>Displays options as selectable chips.</summary>
    [BuilderEnumValue("chips")] Chips,
}
