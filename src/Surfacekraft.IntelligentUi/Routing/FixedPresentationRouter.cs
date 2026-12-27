namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Deterministic <see cref="IPresentationRouter"/> that always returns a fixed <see cref="PresentationDecision"/>.
/// </summary>
public sealed class FixedPresentationRouter : IPresentationRouter
{
    private readonly PresentationDecision _decision;

    /// <summary>Initializes a new <see cref="FixedPresentationRouter"/> returning <paramref name="mode"/>.</summary>
    public FixedPresentationRouter(
        PresentationMode mode,
        string? visualizationKind = null,
        string source = "fixed")
    {
        var kind = !string.IsNullOrWhiteSpace(visualizationKind)
            ? visualizationKind
            : mode switch
            {
                PresentationMode.Text => "text",
                PresentationMode.A2ui => "a2ui_surface",
                PresentationMode.IntelligentUi => "interactive_diagram",
                _ => "text",
            };

        _decision = new PresentationDecision(mode, kind, Confidence: 1.0, Source: source);
    }

    /// <summary>Initializes a new <see cref="FixedPresentationRouter"/> returning <paramref name="decision"/>.</summary>
    public FixedPresentationRouter(PresentationDecision decision)
    {
        ArgumentNullException.ThrowIfNull(decision);
        _decision = decision;
    }

    /// <inheritdoc />
    public Task<PresentationDecision> RouteAsync(
        PresentationRoutingContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Task.FromResult(_decision);
    }
}
