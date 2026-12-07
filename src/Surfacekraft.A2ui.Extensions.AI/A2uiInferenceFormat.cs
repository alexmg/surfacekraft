namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// Selects the A2UI inference format used when prompting the model and parsing its responses.
/// </summary>
public enum A2uiInferenceFormat
{
    /// <summary>
    /// Compact A2UI Express DSL inside <c>&lt;a2ui&gt;...&lt;/a2ui&gt;</c> tags.
    /// </summary>
    Express,

    /// <summary>
    /// Direct A2UI JSON messages inside <c>&lt;a2ui-json&gt;...&lt;/a2ui-json&gt;</c> tags.
    /// </summary>
    DirectJson,
}
