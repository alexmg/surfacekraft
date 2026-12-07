using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder;

/// <summary>
/// Public base class for custom or source-generated strongly-typed builder union wrappers
/// (for example, dynamic enums, dynamic objects, dynamic lists, or JSON Schema <c>oneOf</c>/<c>anyOf</c> unions).
/// Subclasses return their active value from <see cref="GetInnerValue"/> and automatically participate
/// in builder serialization, flattening, and child-slot scanning.
/// </summary>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.NonPublicMethods)]
public abstract class BuilderUnionValue : IBuilderValue
{
    /// <summary>Returns the active underlying value wrapped by this union.</summary>
    protected abstract object? GetInnerValue();

    /// <summary>Serializes this union value to an inline <see cref="JsonNode"/> without flattening child components.</summary>
    public JsonNode? ToJsonNode() => ComponentTreeFlattener.SerializeValue(GetInnerValue(), context: null);

    JsonNode? IBuilderValue.ToJsonNode(FlattenContext? context) =>
        ComponentTreeFlattener.SerializeValue(GetInnerValue(), context);

    void IBuilderValue.ScanChildSlots(FlattenContext context) =>
        ComponentTreeFlattener.ScanValue(GetInnerValue(), context);
}
