
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Validation error raised when one or more components defined in a surface are unreachable from <c>root</c>.
/// </summary>
public sealed class ExpressOrphanComponentError : ExpressValidationError
{
    /// <summary>
    /// Gets the IDs of components that are not reachable from the surface root.
    /// </summary>
    public IReadOnlyList<string> OrphanIds { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressOrphanComponentError"/> class.
    /// </summary>
    /// <param name="orphanIds">The unreachable component IDs.</param>
    public ExpressOrphanComponentError(IEnumerable<string> orphanIds)
        : base(FormatMessage(orphanIds.ToList()))
    {
        OrphanIds = orphanIds.ToList();
    }

    private static string FormatMessage(List<string> orphanIds)
    {
        var ids = string.Join(", ", orphanIds.Select(id => $"'{id}'"));
        var noun = orphanIds.Count == 1 ? "Component" : "Components";
        var verb = orphanIds.Count == 1 ? "is" : "are";
        return $"{noun} {ids} {verb} defined in surface but never referenced from 'root'.";
    }
}
