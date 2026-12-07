namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Selection behavior variant for a <see cref="ChoicePicker"/> component.</summary>
public enum ChoicePickerVariant
{
    /// <summary>Allows selecting multiple options simultaneously.</summary>
    [BuilderEnumValue("multipleSelection")] MultipleSelection,
    /// <summary>Allows selecting only a single option at a time.</summary>
    [BuilderEnumValue("mutuallyExclusive")] MutuallyExclusive,
}
