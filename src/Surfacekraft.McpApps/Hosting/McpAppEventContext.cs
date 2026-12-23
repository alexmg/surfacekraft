using Microsoft.Agents.AI;

namespace Surfacekraft.McpApps;

/// <summary>
/// Ambient per-run sink allowing <see cref="McpAppToolWrapper"/> invocations running inside
/// <c>FunctionInvokingChatClient</c> to emit live AG-UI <c>mcp-app</c> activity events into
/// <see cref="McpAppAguiBridgeAgent"/> without coupling to a specific agent implementation.
/// </summary>
public static class McpAppEventContext
{
    private static readonly AsyncLocal<Action<AgentResponseUpdate>?> CurrentSink = new();

    /// <summary>Gets a value indicating whether an active AG-UI MCP Apps event sink is bound in the current async flow.</summary>
    public static bool HasActiveSink => CurrentSink.Value is not null;

    /// <summary>
    /// Binds <paramref name="emit"/> as the active event sink for the current async execution flow
    /// until the returned scope is disposed.
    /// </summary>
    public static IDisposable BeginScope(Action<AgentResponseUpdate> emit)
    {
        ArgumentNullException.ThrowIfNull(emit);
        var previous = CurrentSink.Value;
        CurrentSink.Value = emit;
        return new SinkScope(previous);
    }

    /// <summary>
    /// Emits <paramref name="update"/> to the active sink if one is bound.
    /// Returns <see langword="true"/> if a sink accepted the update; otherwise <see langword="false"/>.
    /// </summary>
    public static bool TryEmit(AgentResponseUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);
        var sink = CurrentSink.Value;
        if (sink is null)
        {
            return false;
        }

        sink(update);
        return true;
    }

    private sealed class SinkScope(Action<AgentResponseUpdate>? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CurrentSink.Value = previous;
        }
    }
}
