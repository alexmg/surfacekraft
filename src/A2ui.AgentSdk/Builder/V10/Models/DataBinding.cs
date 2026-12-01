using System.Text.Json.Nodes;

namespace A2ui.AgentSdk.Builder.V10;

/// <summary>
/// A2UI v1.0 two-way data model binding serializing to <c>{"@path": "..."}</c>.
/// Preserves both absolute (<c>/user/name</c>) and relative (<c>title</c>) paths verbatim.
/// </summary>
public sealed class DataBinding : BuilderBaseModel, IEquatable<DataBinding>
{
    internal DataBinding()
    {
        Path = string.Empty;
    }

    public DataBinding(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        Path = path;
    }

    [BuilderProperty("@path", Required = true)]
    public string Path { get; set; }

    public static DataBinding FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DataBinding>(json, options);

    public bool Equals(DataBinding? other) =>
        other is not null && string.Equals(Path, other.Path, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is DataBinding other && Equals(other);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Path);

    public override string ToString() => $"DataBinding({Path})";
}
