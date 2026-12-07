using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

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

    /// <summary>Initializes a new <see cref="DataBinding"/> targeting <paramref name="path"/>.</summary>
    /// <param name="path">The JSON Pointer path in the data model (absolute or relative).</param>
    public DataBinding(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        Path = path;
    }

    /// <summary>JSON Pointer path to a value in the data model (serialized as <c>@path</c>).</summary>
    [BuilderProperty("@path", Required = true)]
    public string Path { get; set; }

    /// <summary>Deserializes and validates a <see cref="DataBinding"/> from JSON.</summary>
    /// <param name="json">The wire-format JSON object.</param>
    /// <param name="options">Optional validation settings; defaults to <see cref="BuilderValidationOptions.Strict"/>.</param>
    /// <returns>The deserialized <see cref="DataBinding"/> instance.</returns>
    public static DataBinding FromJson(JsonObject json, BuilderValidationOptions? options = null) =>
        FromJson<DataBinding>(json, options);

    /// <inheritdoc />
    public bool Equals(DataBinding? other) =>
        other is not null && string.Equals(Path, other.Path, StringComparison.Ordinal);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is DataBinding other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Path);

    /// <inheritdoc />
    public override string ToString() => $"DataBinding({Path})";
}
