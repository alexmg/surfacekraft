namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Presentation rail selected for an Open Intelligent UI agent turn.
/// </summary>
public enum PresentationMode
{
    /// <summary>Respond with direct assistant prose/markdown (no UI widget).</summary>
    Text = 0,

    /// <summary>Compose a structured, schema-validated A2UI v1.0 surface.</summary>
    A2ui = 1,

    /// <summary>Generate a sandboxed HTML/CSS/SVG/JS widget via <c>open-generative-ui</c>.</summary>
    IntelligentUi = 2,
}
