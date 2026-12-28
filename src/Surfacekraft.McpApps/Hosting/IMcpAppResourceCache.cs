namespace Surfacekraft.McpApps;

/// <summary>
/// Cache for validated MCP App <c>ui://</c> HTML resource snapshots so repeated tool invocations
/// avoid re-fetching static app bundles from the owning MCP server.
/// </summary>
public interface IMcpAppResourceCache
{
    /// <summary>Attempts to retrieve a cached <see cref="McpAppResourceSnapshot"/> for <paramref name="serverId"/> and <paramref name="resourceUri"/>.</summary>
    bool TryGet(string serverId, string resourceUri, out McpAppResourceSnapshot? snapshot);

    /// <summary>Stores or updates a cached <see cref="McpAppResourceSnapshot"/>.</summary>
    void Set(string serverId, string resourceUri, McpAppResourceSnapshot snapshot);

    /// <summary>Invalidates a single cached resource URI on <paramref name="serverId"/>.</summary>
    void Invalidate(string serverId, string resourceUri);

    /// <summary>Invalidates all cached resources for <paramref name="serverId"/> (for example, on <c>notifications/resources/list_changed</c>).</summary>
    void InvalidateServer(string serverId);
}
