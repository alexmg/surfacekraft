using System.Diagnostics;
using Surfacekraft.A2ui.Playground.CodeAnalyzer;
using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Playground.Mcp;

/// <summary>
/// Wraps an MCP <see cref="AIFunction"/> with collision-safe name override,
/// per-call timeout enforcement, and <see cref="GliderMcpService.ActivitySource"/> telemetry spans.
/// </summary>
internal sealed class TracedCustomMcpTool : DelegatingAIFunction
{
    private readonly string _serverId;
    private readonly string _serverName;
    private readonly string _rawToolName;
    private readonly string _exposedName;
    private readonly TimeSpan _toolTimeout;

    public TracedCustomMcpTool(
        AIFunction innerFunction,
        string serverId,
        string serverName,
        string rawToolName,
        string exposedName,
        TimeSpan toolTimeout)
        : base(innerFunction)
    {
        _serverId = serverId;
        _serverName = serverName;
        _rawToolName = rawToolName;
        _exposedName = exposedName;
        _toolTimeout = toolTimeout > TimeSpan.Zero ? toolTimeout : TimeSpan.FromSeconds(60);
    }

    public override string Name => _exposedName;

    public TracedCustomMcpTool WithExposedName(string exposedName) =>
        string.Equals(_exposedName, exposedName, StringComparison.Ordinal)
            ? this
            : new TracedCustomMcpTool(InnerFunction, _serverId, _serverName, _rawToolName, exposedName, _toolTimeout);

    protected override async ValueTask<object?> InvokeCoreAsync(
        AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        using var activity = GliderMcpService.ActivitySource.StartActivity($"mcp.tool.{_rawToolName}");
        activity?.SetTag("mcp.server.id", _serverId);
        activity?.SetTag("mcp.server.name", _serverName);
        activity?.SetTag("mcp.tool.name", _rawToolName);
        if (!string.Equals(_exposedName, _rawToolName, StringComparison.Ordinal))
        {
            activity?.SetTag("mcp.tool.exposed_name", _exposedName);
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_toolTimeout);

        try
        {
            return await base.InvokeCoreAsync(arguments, timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeoutCts.IsCancellationRequested)
        {
            var timeoutMsg = $"MCP tool '{_rawToolName}' on server '{_serverName}' timed out after {(int)_toolTimeout.TotalSeconds}s.";
            activity?.SetStatus(ActivityStatusCode.Error, timeoutMsg);
            throw new TimeoutException(timeoutMsg);
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            throw;
        }
    }
}
