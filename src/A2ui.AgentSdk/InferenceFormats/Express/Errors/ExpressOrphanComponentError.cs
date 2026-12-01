
namespace A2ui.AgentSdk.InferenceFormats.Express;

public sealed class ExpressOrphanComponentError : ExpressValidationError
{
    public IReadOnlyList<string> OrphanIds { get; }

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
