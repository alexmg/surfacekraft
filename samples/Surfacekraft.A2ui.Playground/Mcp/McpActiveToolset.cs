using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Playground.Mcp;

public sealed record McpActiveToolset(
    IReadOnlyList<AIFunction> Tools,
    IReadOnlyDictionary<string, McpToolAttribution> AttributionByExposedName,
    IReadOnlyList<McpActiveServerSummary> ActiveServers);
