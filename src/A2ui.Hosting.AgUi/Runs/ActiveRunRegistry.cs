using System.Collections.Concurrent;

namespace A2ui.Hosting.AgUi;

/// <summary>
/// Tracks active AG-UI runs per thread so in-flight runs can be cancelled or superseded by thread/run ID.
/// </summary>
public sealed class ActiveRunRegistry
{
    internal sealed record ActiveRun(string? RunId, CancellationTokenSource Cts);

    private readonly ConcurrentDictionary<string, ActiveRun> _runs = new(StringComparer.Ordinal);

    public Registration Register(string threadId, string? runId, CancellationToken requestCancellation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(threadId);

        var linked = CancellationTokenSource.CreateLinkedTokenSource(requestCancellation);
        var entry = new ActiveRun(runId, linked);
        if (_runs.TryRemove(threadId, out var previous))
        {
            TryCancelOnly(previous);
        }

        _runs[threadId] = entry;
        return new Registration(this, threadId, entry);
    }

    public bool TryStop(string threadId, string? runId = null)
    {
        if (string.IsNullOrWhiteSpace(threadId) || !_runs.TryGetValue(threadId, out var current))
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
        try
        {
            entry.Cts.Dispose();
        }
        catch (ObjectDisposedException)
        {
        }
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
            Token = entry.Cts.Token;
        }

        public CancellationToken Token { get; }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                _registry.Release(_threadId, _entry);
            }
        }
    }
}
