using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Builder;

/// <summary>
/// Internal interface implemented by strongly-typed builder union wrappers
/// (e.g., <c>DynamicString</c>, <c>ChildList</c>, <c>IconNameValue</c>).
/// </summary>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.NonPublicMethods)]
internal interface IBuilderValue
{
    JsonNode? ToJsonNode(FlattenContext? context);
    void ScanChildSlots(FlattenContext context);
}
