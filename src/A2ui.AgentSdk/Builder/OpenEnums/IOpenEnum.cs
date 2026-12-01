using System.Diagnostics.CodeAnalysis;

namespace A2ui.AgentSdk.Builder;

[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)]
internal interface IOpenEnum
{
    string Value { get; }
    bool IsKnown { get; }
}
