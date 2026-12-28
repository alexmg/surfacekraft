using Surfacekraft.Abstractions;

namespace Surfacekraft.McpApps;

/// <summary>
/// Configuration options for MCP Apps hosting, AG-UI activity emission, and mediated host RPC endpoints.
/// </summary>
public sealed class McpAppHostOptions
{
    /// <summary>Gets or sets the base route prefix for host bridge endpoints (default <c>"/api/mcp-apps"</c>).</summary>
    public string RoutePrefix { get; set; } = "/api/mcp-apps";

    /// <summary>
    /// Gets or sets the maximum UTF-8 HTML byte size inlined directly inside an AG-UI <c>ACTIVITY_SNAPSHOT</c>
    /// (default 64 KiB). Larger HTML bundles set <c>resourcePending: true</c> and load lazily from
    /// <c>GET {RoutePrefix}/resource?appId=...</c>.
    /// </summary>
    public int InlineHtmlMaxBytes { get; set; } = McpAppConstants.DefaultInlineHtmlMaxBytes;

    /// <summary>Gets or sets the maximum accepted JSON request body size in bytes for host bridge POST endpoints (default 256 KiB).</summary>
    public int MaxRequestBodyBytes { get; set; } = 256 * 1024;

    /// <summary>Gets or sets the maximum number of active MCP App invocations retained in <see cref="InMemoryMcpAppHostRegistry"/> (default 512).</summary>
    public int MaxRegistryEntries { get; set; } = 512;

    /// <summary>Gets or sets the sliding TTL for registered MCP App invocations in <see cref="InMemoryMcpAppHostRegistry"/> (default 2 hours).</summary>
    public TimeSpan RegistryEntryTtl { get; set; } = TimeSpan.FromHours(2);

    /// <summary>Gets or sets the TTL for server-issued single-use confirmation challenge tokens (default 5 minutes).</summary>
    public TimeSpan ConfirmationTokenTtl { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Gets or sets the TTL for cached <c>ui://</c> HTML resources in <see cref="InMemoryMcpAppResourceCache"/> (default 15 minutes).</summary>
    public TimeSpan ResourceCacheTtl { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>Gets or sets the maximum number of <c>ui://</c> resources retained in <see cref="InMemoryMcpAppResourceCache"/> (default 256).</summary>
    public int MaxCachedResources { get; set; } = 256;

    /// <summary>When <see langword="true"/>, allows <c>http://localhost</c>/<c>http://127.0.0.1</c> origins in resource CSP declarations.</summary>
    public bool AllowLoopbackHttpCsp { get; set; }

    /// <summary>
    /// Gets or sets the timeout applied to each MCP client request issued by <see cref="McpAppClientSession"/>.
    /// <see cref="TimeSpan.Zero"/> (default) uses built-in limits of 30 s for resource reads and 60 s for tool calls.
    /// </summary>
    public TimeSpan ClientRequestTimeout { get; set; }

    /// <summary>
    /// When <see langword="true"/>, every mediated host endpoint rejects requests that have no session key
    /// (for example, anonymous callers) with <c>401</c> instead of treating them as an unbound shared session.
    /// Defaults to <see langword="false"/> for local development; enable it on any host exposed beyond localhost.
    /// </summary>
    public bool RequireSessionBinding { get; set; }

    /// <summary>
    /// When <see langword="true"/>, backend tool error messages are returned to the guest app in the
    /// <c>error</c> field of <c>POST {RoutePrefix}/tools/call</c> responses. Defaults to <see langword="false"/>:
    /// the message is logged and the guest receives a generic failure so exception text never leaks.
    /// </summary>
    public bool IncludeToolErrorDetails { get; set; }

    /// <summary>Gets the deny-by-default mediation policy applied to guest-initiated RPC calls.</summary>
    public McpAppBridgePolicy Policy { get; } = new();

    /// <summary>
    /// Gets or sets how <c>McpAppAguiBridgeAgent</c> treats secondary A2UI / Intelligent UI activity frames once an
    /// <c>mcp-app</c> activity has been emitted in the same turn. Defaults to <see cref="McpAppCollisionPolicy.AllowBoth"/>.
    /// Configure it here when the bridge wraps a hybrid agent; the bridge sits outside the hybrid agent, so the hybrid agent
    /// cannot see the bridge's <c>mcp-app</c> frames.
    /// </summary>
    public McpAppCollisionPolicy CollisionPolicy { get; set; } = McpAppCollisionPolicy.AllowBoth;
}
