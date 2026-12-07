using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder;

/// <summary>
/// State threaded through a two-pass flatten of a <see cref="ComponentBuilderNode"/> tree.
/// </summary>
internal sealed class FlattenContext
{
    private sealed class ReferenceEqualityComparer<T> : IEqualityComparer<T> where T : class
    {
        public static readonly ReferenceEqualityComparer<T> Instance = new();
        public bool Equals(T? x, T? y) => ReferenceEquals(x, y);
        public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
    }

    public FlattenContext(
        string prefix,
        IdAllocator? allocator = null,
        HashSet<string>? reserved = null)
    {
        Prefix = prefix;
        Allocator = allocator;
        Reserved = reserved ?? new HashSet<string>(StringComparer.Ordinal);
    }

    public string Prefix { get; }
    public IdAllocator? Allocator { get; }
    public HashSet<string> Reserved { get; }
    public List<JsonObject> Components { get; } = [];
    public Dictionary<ComponentBuilderNode, string> Assigned { get; } = new(ReferenceEqualityComparer<ComponentBuilderNode>.Instance);
    public HashSet<ComponentBuilderNode> Visited { get; } = new(ReferenceEqualityComparer<ComponentBuilderNode>.Instance);

    /// <summary>True during Pass 1 while reserving author-supplied IDs before allocation.</summary>
    public bool Scanning => Allocator is null;
}
