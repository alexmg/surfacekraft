using System.Diagnostics.CodeAnalysis;

namespace Surfacekraft.A2ui.AgentSdk.Builder;

[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)]
internal interface IOpenEnum
{
    string Value { get; }
    bool IsKnown { get; }
}
