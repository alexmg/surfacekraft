namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Selects the presentation rail (<see cref="PresentationMode.Text"/>, <see cref="PresentationMode.A2ui"/>,
/// or <see cref="PresentationMode.OpenGenUi"/>) for a user turn.
/// </summary>
public interface IPresentationRouter
{
    /// <summary>Evaluates <paramref name="context"/> and returns a typed <see cref="PresentationDecision"/>.</summary>
    Task<PresentationDecision> RouteAsync(
        PresentationRoutingContext context,
        CancellationToken cancellationToken = default);
}
