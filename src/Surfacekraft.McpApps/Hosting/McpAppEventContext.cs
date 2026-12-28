using System.Collections.Concurrent;
using Microsoft.Extensions.AI;

namespace Surfacekraft.McpApps;

/// <summary>
/// Transport-neutral ambient per-run sink allowing <see cref="McpAppToolWrapper"/> invocations running inside
/// <c>FunctionInvokingChatClient</c> to emit live MCP App <see cref="AIContent"/> events
/// (<see cref="McpAppToolInputPartialContent"/>, <see cref="McpAppLaunchContent"/>, <see cref="McpAppResultContent"/>)
/// into <see cref="McpAppsChatClient"/> or AG-UI bridge agents, and share pre-fetched <c>ui://</c> resources
/// started during <c>tool-input-partial</c> streaming.
/// </summary>
public static class McpAppEventContext
{
    private static readonly AsyncLocal<SinkState?> CurrentState = new();

    /// <summary>Gets a value indicating whether an active MCP Apps event sink is bound in the current async flow.</summary>
    public static bool HasActiveSink => CurrentState.Value is not null;

    /// <summary>
    /// Binds <paramref name="emit"/> as the active <see cref="AIContent"/> event sink for the current async
    /// execution flow until the returned scope is disposed.
    /// </summary>
    public static IDisposable BeginScope(Action<AIContent> emit)
    {
        ArgumentNullException.ThrowIfNull(emit);
        var previous = CurrentState.Value;
        CurrentState.Value = new SinkState(emit);
        return new SinkScope(previous);
    }

    /// <summary>
    /// Emits <paramref name="content"/> to the active sink if one is bound.
    /// Returns <see langword="true"/> if a sink accepted the content; otherwise <see langword="false"/>.
    /// </summary>
    public static bool TryEmit(AIContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var state = CurrentState.Value;
        if (state is null)
        {
            return false;
        }

        state.Emit(content);
        return true;
    }

    internal static void EnqueuePreflight(
        string exposedToolName,
        string appId,
        Task<McpAppResourceSnapshot?> resourceTask,
        bool snapshotAlreadyEmitted)
    {
        var state = CurrentState.Value;
        if (state is null)
        {
            return;
        }

        var queue = state.Preflights.GetOrAdd(exposedToolName, static _ => new ConcurrentQueue<PreflightEntry>());
        queue.Enqueue(new PreflightEntry(appId, resourceTask, snapshotAlreadyEmitted));
    }

    internal static bool TryDequeuePreflight(
        string exposedToolName,
        out string appId,
        out Task<McpAppResourceSnapshot?> resourceTask,
        out bool snapshotAlreadyEmitted)
    {
        appId = string.Empty;
        resourceTask = Task.FromResult<McpAppResourceSnapshot?>(null);
        snapshotAlreadyEmitted = false;

        var state = CurrentState.Value;
        if (state is null ||
            !state.Preflights.TryGetValue(exposedToolName, out var queue) ||
            !queue.TryDequeue(out var entry))
        {
            return false;
        }

        appId = entry.AppId;
        resourceTask = entry.ResourceTask;
        snapshotAlreadyEmitted = entry.SnapshotAlreadyEmitted;
        return true;
    }

    private sealed record PreflightEntry(
        string AppId,
        Task<McpAppResourceSnapshot?> ResourceTask,
        bool SnapshotAlreadyEmitted);

    private sealed class SinkState(Action<AIContent> emit)
    {
        public Action<AIContent> Emit { get; } = emit;
        public ConcurrentDictionary<string, ConcurrentQueue<PreflightEntry>> Preflights { get; } =
            new(StringComparer.Ordinal);
    }

    private sealed class SinkScope(SinkState? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CurrentState.Value = previous;
        }
    }
}
