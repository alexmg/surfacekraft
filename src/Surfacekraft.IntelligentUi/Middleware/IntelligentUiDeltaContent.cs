using Microsoft.Extensions.AI;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// <see cref="AIContent"/> emitted by <see cref="IntelligentUiChatClient"/> carrying a transport-neutral
/// <see cref="IntelligentUiDelta"/> mutation for progressive widget rendering.
/// </summary>
public sealed class IntelligentUiDeltaContent(IntelligentUiDelta delta) : AIContent
{
    /// <summary>Gets the incremental widget delta.</summary>
    public IntelligentUiDelta Delta { get; } = delta ?? throw new ArgumentNullException(nameof(delta));
}
