using Microsoft.Extensions.AI;
using Surfacekraft.McpApps;

namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed record McpDiscoveredTool(
    AIFunction Function,
    string Name,
    string? Title,
    string? Description,
    bool? ReadOnlyHint,
    bool? DestructiveHint,
    bool? IdempotentHint,
    bool? OpenWorldHint,
    McpAppToolMetadata? UiMetadata = null);
