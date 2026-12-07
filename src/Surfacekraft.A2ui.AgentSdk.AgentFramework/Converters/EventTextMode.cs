
namespace Surfacekraft.A2ui.AgentSdk.AgentFramework;

/// <summary>
/// Specifies whether text extracted from agent events represents complete responses or incremental streaming chunks.
/// </summary>
public enum EventTextMode
{
    /// <summary>Treats each text event as a complete agent response.</summary>
    CompleteResponse,

    /// <summary>Treats each text event as an incremental chunk fed into a streaming parser.</summary>
    StreamingChunk,
}
