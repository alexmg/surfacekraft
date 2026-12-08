using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed record McpDiscoveredTool(
    AIFunction Function,
    string Name,
    string? Title,
    string? Description,
    bool? ReadOnlyHint,
    bool? DestructiveHint,
    bool? IdempotentHint,
    bool? OpenWorldHint);
