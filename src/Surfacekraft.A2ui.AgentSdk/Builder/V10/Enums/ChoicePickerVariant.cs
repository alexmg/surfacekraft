namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Selection behavior hint for a <see cref="ChoicePicker"/> component.</summary>
public enum ChoicePickerVariant
{
    /// <summary>Allows selecting multiple options simultaneously (<c>"multipleSelection"</c>).</summary>
    [BuilderEnumValue("multipleSelection")] MultipleSelection,

    /// <summary>Allows selecting only one option at a time (<c>"mutuallyExclusive"</c>).</summary>
    [BuilderEnumValue("mutuallyExclusive")] MutuallyExclusive,
}
