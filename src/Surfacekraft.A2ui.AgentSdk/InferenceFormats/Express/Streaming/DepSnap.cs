
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

internal sealed class DepSnap : IEquatable<DepSnap>
{
    public object? Ast { get; }
    public string? CompId { get; }

    public DepSnap(object? ast, string? compId)
    {
        Ast = ast;
        CompId = compId;
    }

    public bool Equals(DepSnap? other) =>
        other is not null &&
        ReferenceEquals(Ast, other.Ast) &&
        string.Equals(CompId, other.CompId, StringComparison.Ordinal);

    public override bool Equals(object? obj) => Equals(obj as DepSnap);
    public override int GetHashCode() => HashCode.Combine(Ast, CompId);
}
