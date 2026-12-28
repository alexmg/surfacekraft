using McpAppsSdk = ModelContextProtocol.Extensions.Apps.McpApps;

namespace Surfacekraft.McpApps;

/// <summary>
/// Wire-protocol constants for MCP Apps (SEP-1865 / <c>io.modelcontextprotocol/ui</c>)
/// and Surfacekraft's AG-UI <c>mcp-app</c> activity envelope.
/// </summary>
public static class McpAppConstants
{
    /// <summary>Official MCP Apps extension identifier (<c>io.modelcontextprotocol/ui</c>).</summary>
    public const string ExtensionId = McpAppsSdk.ExtensionId;

    /// <summary>Official MCP App HTML resource MIME type (<c>text/html;profile=mcp-app</c>).</summary>
    public const string HtmlMimeType = McpAppsSdk.HtmlMimeType;

    /// <summary>AG-UI activity type emitted by Surfacekraft for MCP Apps surfaces.</summary>
    public const string ActivityType = "mcp-app";

    /// <summary>URI scheme required for MCP App UI resources (<c>ui</c>).</summary>
    public const string UiUriScheme = "ui";

    /// <summary>Modern nested metadata key (<c>_meta.ui</c>).</summary>
    public const string UiMetaKey = "ui";

    /// <summary>Legacy flat tool metadata key (<c>_meta["ui/resourceUri"]</c>).</summary>
    public const string LegacyResourceUriMetaKey = "ui/resourceUri";

    /// <summary>JSON-RPC method for iframe initialization handshake.</summary>
    public const string MethodInitialize = "ui/initialize";

    /// <summary>JSON-RPC notification sent by guest when initialized.</summary>
    public const string MethodInitialized = "ui/notifications/initialized";

    /// <summary>JSON-RPC notification delivering complete tool arguments from host to guest.</summary>
    public const string MethodToolInput = "ui/notifications/tool-input";

    /// <summary>JSON-RPC notification delivering partial streaming tool arguments from host to guest.</summary>
    public const string MethodToolInputPartial = "ui/notifications/tool-input-partial";

    /// <summary>JSON-RPC notification delivering tool execution result from host to guest.</summary>
    public const string MethodToolResult = "ui/notifications/tool-result";

    /// <summary>JSON-RPC notification reporting container or content size changes.</summary>
    public const string MethodSizeChanged = "ui/notifications/size-changed";

    /// <summary>JSON-RPC request from guest to inject a follow-up user message into the conversation.</summary>
    public const string MethodMessage = "ui/message";

    /// <summary>JSON-RPC request from guest to open an external URL safely via the host.</summary>
    public const string MethodOpenLink = "ui/open-link";

    /// <summary>JSON-RPC request from guest to update model context state for subsequent turns.</summary>
    public const string MethodUpdateModelContext = "ui/update-model-context";

    /// <summary>JSON-RPC request from guest to switch display mode (<c>inline</c>, <c>fullscreen</c>, or <c>pip</c>).</summary>
    public const string MethodRequestDisplayMode = "ui/request-display-mode";

    /// <summary>JSON-RPC notification from host reporting theme, locale, or display-mode context changes.</summary>
    public const string MethodHostContextChanged = "ui/notifications/host-context-changed";

    /// <summary>JSON-RPC notification from host informing the guest that the originating tool call was cancelled.</summary>
    public const string MethodToolCancelled = "ui/notifications/tool-cancelled";

    /// <summary>JSON-RPC notification from host sent before tearing down the guest iframe.</summary>
    public const string MethodTeardown = "ui/notifications/teardown";

    /// <summary>MCP JSON-RPC method for guest-initiated server tool invocation.</summary>
    public const string MethodToolsCall = "tools/call";

    /// <summary>MCP JSON-RPC method for guest-initiated server resource reads.</summary>
    public const string MethodResourcesRead = "resources/read";

    /// <summary>Minimum clamped iframe height in pixels.</summary>
    public const int MinHeightPx = 50;

    /// <summary>Maximum clamped iframe height in pixels.</summary>
    public const int MaxHeightPx = 4000;

    /// <summary>Default maximum UTF-8 HTML byte length inlined directly in an AG-UI activity snapshot (64 KiB).</summary>
    public const int DefaultInlineHtmlMaxBytes = 64 * 1024;

    /// <summary>Diagnostic code: missing or invalid <c>ui://</c> resource URI.</summary>
    public const string DiagnosticInvalidResourceUri = "MCPAPP001";

    /// <summary>Diagnostic code: missing or empty HTML payload.</summary>
    public const string DiagnosticEmptyHtml = "MCPAPP002";

    /// <summary>Diagnostic code: invalid, wildcard, or non-HTTP(S) CSP origin stripped.</summary>
    public const string DiagnosticInvalidCspOrigin = "MCPAPP003";

    /// <summary>Diagnostic code: disallowed or unrecognized iframe sandbox permission stripped.</summary>
    public const string DiagnosticDisallowedPermission = "MCPAPP004";

    /// <summary>Diagnostic code: disallowed <c>ui/open-link</c> URL scheme.</summary>
    public const string DiagnosticDisallowedOpenLink = "MCPAPP005";

    /// <summary>Formats the deterministic AG-UI activity message ID for an MCP App invocation.</summary>
    public static string FormatActivityMessageId(string appId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appId);
        return $"mcp-app:{appId}";
    }
}
