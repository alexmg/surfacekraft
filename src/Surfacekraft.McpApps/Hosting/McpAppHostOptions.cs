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

    /// <summary>Gets the deny-by-default mediation policy applied to guest-initiated RPC calls.</summary>
    public McpAppBridgePolicy Policy { get; } = new();
}
