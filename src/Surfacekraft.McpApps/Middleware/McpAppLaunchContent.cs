using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace Surfacekraft.McpApps;

/// <summary>
/// Transport-neutral <see cref="AIContent"/> emitted when an MCP App tool invocation launches a
/// validated <c>ui://</c> app resource with complete tool arguments.
/// </summary>
public sealed class McpAppLaunchContent(
    McpAppInvocationRecord record,
    JsonObject toolInput,
    McpAppHostOptions options,
    bool wasPrelaunched = false) : AIContent
{
    /// <summary>Gets the registered MCP App invocation record.</summary>
    public McpAppInvocationRecord Record { get; } = record ?? throw new ArgumentNullException(nameof(record));

    /// <summary>Gets the complete JSON tool arguments.</summary>
    public JsonObject ToolInput { get; } = toolInput ?? throw new ArgumentNullException(nameof(toolInput));

    /// <summary>Gets the host options active when the app launched.</summary>
    public McpAppHostOptions Options { get; } = options ?? throw new ArgumentNullException(nameof(options));

    /// <summary>Gets a value indicating whether an initial streaming snapshot was already emitted during <c>tool-input-partial</c>.</summary>
    public bool WasPrelaunched { get; } = wasPrelaunched;
}
