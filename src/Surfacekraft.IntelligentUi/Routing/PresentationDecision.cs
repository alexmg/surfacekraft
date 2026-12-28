namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Typed routing decision emitted by an <see cref="IPresentationRouter"/> for a single user turn.
/// </summary>
/// <param name="Mode">Target presentation rail (<see cref="PresentationMode.Text"/>, <see cref="PresentationMode.A2ui"/>, <see cref="PresentationMode.IntelligentUi"/>, or <see cref="PresentationMode.McpApp"/>).</param>
/// <param name="VisualizationKind">Canonical visualization category (for example, <c>"text"</c>, <c>"table"</c>, <c>"bar_chart"</c>, <c>"interactive_diagram"</c>, <c>"calculator"</c>, or <c>"mcp_app"</c>).</param>
/// <param name="Confidence">Classifier confidence in <c>[0.0, 1.0]</c>.</param>
/// <param name="Source">Identifier of the router or override that produced the decision (for example, <c>"explicit"</c>, <c>"sticky-a2ui"</c>, <c>"chat-client"</c>, or <c>"jev"</c>).</param>
/// <param name="Guidance">Optional turn-specific rendering guidance appended to the target rail's instructions.</param>
public sealed record PresentationDecision(
    PresentationMode Mode,
    string VisualizationKind,
    double Confidence = 1.0,
    string Source = "fixed",
    string? Guidance = null)
{
    /// <summary>Gets the wire-friendly mode name (<c>"text"</c>, <c>"a2ui"</c>, <c>"open_generative_ui"</c>, or <c>"mcp_apps"</c>).</summary>
    public string ModeWireName => Mode switch
    {
        PresentationMode.Text => "text",
        PresentationMode.A2ui => "a2ui",
        PresentationMode.IntelligentUi => "open_generative_ui",
        PresentationMode.McpApp => "mcp_apps",
        _ => "text",
    };

    /// <summary>Creates a plain-text <see cref="PresentationDecision"/>.</summary>
    public static PresentationDecision Text(string source = "fixed", double confidence = 1.0, string? guidance = null) =>
        new(PresentationMode.Text, "text", confidence, source, guidance);

    /// <summary>Creates an A2UI <see cref="PresentationDecision"/>.</summary>
    public static PresentationDecision A2ui(
        string visualizationKind = "a2ui_surface",
        string source = "fixed",
        double confidence = 1.0,
        string? guidance = null) =>
        new(PresentationMode.A2ui, visualizationKind, confidence, source, guidance);

    /// <summary>Creates an Intelligent UI widget <see cref="PresentationDecision"/>.</summary>
    public static PresentationDecision IntelligentUi(
        string visualizationKind = "interactive_diagram",
        string source = "fixed",
        double confidence = 1.0,
        string? guidance = null) =>
        new(PresentationMode.IntelligentUi, visualizationKind, confidence, source, guidance);

    /// <summary>Creates an MCP App tool-first <see cref="PresentationDecision"/>.</summary>
    public static PresentationDecision McpApp(
        string visualizationKind = "mcp_app",
        string source = "fixed",
        double confidence = 1.0,
        string? guidance = null) =>
        new(PresentationMode.McpApp, visualizationKind, confidence, source, guidance);
}
