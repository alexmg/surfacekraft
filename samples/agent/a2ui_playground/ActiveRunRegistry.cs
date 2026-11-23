using System.Collections.Concurrent;

namespace A2uiPlayground.Sample;

/// <summary>
/// Tracks active AG-UI runs per thread so <c>POST /api/copilotkit/agent/{agentId}/stop/{threadId}</c>
/// can cancel in-flight LLM generation immediately.
/// </summary>
public sealed class ActiveRunRegistry
{
    internal sealed record ActiveRun(string? RunId, CancellationTokenSource Cts);

    private readonly ConcurrentDictionary<string, ActiveRun> _runs = new(StringComparer.Ordinal);

    public Registration Register(string threadId, string? runId, CancellationToken requestCancellation)
    {
        var linked = CancellationTokenSource.CreateLinkedTokenSource(requestCancellation);
        var entry = new ActiveRun(runId, linked);
        if (_runs.TryRemove(threadId, out var previous))
        {
            TryCancelAndDispose(previous);
        }

        _runs[threadId] = entry;
        return new Registration(this, threadId, entry);
    }

    public bool TryStop(string threadId, string? runId = null)
    {
        if (!_runs.TryGetValue(threadId, out var current))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(runId) &&
            !string.Equals(current.RunId, runId, StringComparison.Ordinal))
        {
            return false;
        }

        if (_runs.TryRemove(new KeyValuePair<string, ActiveRun>(threadId, current)))
        {
            TryCancelOnly(current);
            return true;
        }

        return false;
    }

    private void Release(string threadId, ActiveRun entry)
    {
        _runs.TryRemove(new KeyValuePair<string, ActiveRun>(threadId, entry));
        entry.Cts.Dispose();
    }

    private static void TryCancelOnly(ActiveRun run)
    {
        try
        {
            run.Cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private static void TryCancelAndDispose(ActiveRun run)
    {
        TryCancelOnly(run);
        try
        {
            run.Cts.Dispose();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public sealed class Registration : IDisposable
    {
        private readonly ActiveRunRegistry _registry;
        private readonly string _threadId;
        private readonly ActiveRun _entry;
        private int _disposed;

        internal Registration(ActiveRunRegistry registry, string threadId, ActiveRun entry)
        {
            _registry = registry;
            _threadId = threadId;
            _entry = entry;
        }

        public CancellationToken Token => _entry.Cts.Token;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                _registry.Release(_threadId, _entry);
            }
        }
    }
}
