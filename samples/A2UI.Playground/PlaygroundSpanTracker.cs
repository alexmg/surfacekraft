using System.Collections.Concurrent;
using System.Diagnostics;
using A2UI.AgentSdk.Diagnostics;

namespace A2uiPlayground.Sample;

internal sealed record PlaygroundSpanStageSummary(
    string Name,
    int Count,
    double DurationMs,
    double MaxMs,
    int Errors);

internal sealed record PlaygroundRunSpanSummary(
    string? TraceId,
    IReadOnlyList<PlaygroundSpanStageSummary> Stages);

/// <summary>
/// Captures <see cref="A2uiDiagnostics.ActivitySourceName"/> (<c>A2UI.AgentSdk</c>)
/// <see cref="Activity"/> span timings scoped to each Playground agent run.
/// </summary>
public sealed class PlaygroundSpanTracker : IDisposable
{
    private static readonly TimeSpan StaleRunLifetime = TimeSpan.FromMinutes(30);

    private static readonly Dictionary<string, int> PreferredOrder = new(StringComparer.Ordinal)
    {
        ["a2ui.stream"] = 0,
        ["a2ui.parse"] = 1,
        ["a2ui.validate"] = 2,
        ["a2ui.macro.expand"] = 3,
        ["a2ui.decompile"] = 4,
        ["a2ui.processor.create"] = 5,
        ["a2ui.chat"] = 6,
    };

    private readonly ActivityListener _listener;
    private readonly ConcurrentDictionary<ActivityTraceId, RunScope> _runsByTraceId = new();
    private readonly ConcurrentDictionary<string, RunScope> _pendingBySurfaceId = new(StringComparer.Ordinal);
    private readonly AsyncLocal<RunScope?> _ambientFallback = new();
    private int _disposed;

    public PlaygroundSpanTracker()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = static source =>
                string.Equals(source.Name, A2uiDiagnostics.ActivitySourceName, StringComparison.Ordinal) ||
                string.Equals(source.Name, RoslynCodeLensMcpService.McpActivitySourceName, StringComparison.Ordinal),
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStarted = OnActivityStarted,
            ActivityStopped = OnActivityStopped,
        };
        ActivitySource.AddActivityListener(_listener);
    }

    internal RunScope StartRun(string surfaceId, Activity? currentActivity)
    {
        PruneStaleRunsIfNeeded();

        var traceId = currentActivity?.TraceId;
        var scope = new RunScope(surfaceId, traceId);

        if (traceId is { } tid && tid != default)
        {
            _runsByTraceId[tid] = scope;
        }
        else if (!string.IsNullOrWhiteSpace(surfaceId))
        {
            _pendingBySurfaceId[surfaceId] = scope;
        }

        return scope;
    }

    internal IDisposable EnterAmbientFallback(RunScope? scope)
    {
        if (scope is null)
        {
            return NoopDisposable.Instance;
        }

        var prev = _ambientFallback.Value;
        _ambientFallback.Value = scope;
        return new AmbientReset(_ambientFallback, prev);
    }

    internal PlaygroundRunSpanSummary CompleteRun(RunScope? scope)
    {
        if (scope is null)
        {
            return new PlaygroundRunSpanSummary(null, []);
        }

        Detach(scope);
        return scope.BuildSummary();
    }

    private void OnActivityStarted(Activity activity)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        if (_runsByTraceId.ContainsKey(activity.TraceId))
        {
            return;
        }

        if (string.Equals(activity.OperationName, "a2ui.chat", StringComparison.Ordinal) &&
            activity.GetTagItem("a2ui.surface.id") is string surfaceId &&
            _pendingBySurfaceId.TryRemove(surfaceId, out var pendingScope))
        {
            pendingScope.BindTraceId(activity.TraceId);
            _runsByTraceId[activity.TraceId] = pendingScope;
        }
    }

    private void OnActivityStopped(Activity activity)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        RunScope? scope = null;
        if (!_runsByTraceId.TryGetValue(activity.TraceId, out scope))
        {
            scope = _ambientFallback.Value;
        }

        if (scope is null || scope.IsCompleted)
        {
            return;
        }

        scope.Record(
            activity.OperationName,
            Math.Max(0, activity.Duration.TotalMilliseconds),
            activity.Status == ActivityStatusCode.Error);
    }

    private void Detach(RunScope scope)
    {
        scope.MarkCompleted();

        if (scope.TraceId is { } tid && tid != default &&
            _runsByTraceId.TryGetValue(tid, out var current) && ReferenceEquals(current, scope))
        {
            _runsByTraceId.TryRemove(new KeyValuePair<ActivityTraceId, RunScope>(tid, scope));
        }

        if (!string.IsNullOrWhiteSpace(scope.SurfaceId) &&
            _pendingBySurfaceId.TryGetValue(scope.SurfaceId, out var pending) && ReferenceEquals(pending, scope))
        {
            _pendingBySurfaceId.TryRemove(new KeyValuePair<string, RunScope>(scope.SurfaceId, scope));
        }
    }

    private void PruneStaleRunsIfNeeded()
    {
        if (_runsByTraceId.Count < 32 && _pendingBySurfaceId.Count < 32)
        {
            return;
        }

        var cutoff = DateTimeOffset.UtcNow - StaleRunLifetime;
        foreach (var kv in _runsByTraceId)
        {
            if (kv.Value.CreatedAtUtc < cutoff || kv.Value.IsCompleted)
            {
                _runsByTraceId.TryRemove(kv);
            }
        }

        foreach (var kv in _pendingBySurfaceId)
        {
            if (kv.Value.CreatedAtUtc < cutoff || kv.Value.IsCompleted)
            {
                _pendingBySurfaceId.TryRemove(kv);
            }
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _listener.Dispose();
        _runsByTraceId.Clear();
        _pendingBySurfaceId.Clear();
    }

    internal sealed class RunScope
    {
        private readonly ConcurrentQueue<(string Name, double DurationMs, bool IsError)> _spans = new();
        private readonly object _gate = new();
        private ActivityTraceId? _traceId;
        private bool _completed;

        public RunScope(string surfaceId, ActivityTraceId? traceId)
        {
            SurfaceId = surfaceId;
            _traceId = traceId is { } tid && tid != default ? tid : null;
            CreatedAtUtc = DateTimeOffset.UtcNow;
        }

        public string SurfaceId { get; }
        public DateTimeOffset CreatedAtUtc { get; }

        public ActivityTraceId? TraceId
        {
            get
            {
                lock (_gate)
                {
                    return _traceId;
                }
            }
        }

        public bool IsCompleted => Volatile.Read(ref _completed);

        public void BindTraceId(ActivityTraceId traceId)
        {
            if (traceId == default)
            {
                return;
            }

            lock (_gate)
            {
                _traceId ??= traceId;
            }
        }

        public void MarkCompleted() => Volatile.Write(ref _completed, true);

        public void Record(string name, double durationMs, bool isError) =>
            _spans.Enqueue((name, durationMs, isError));

        public PlaygroundRunSpanSummary BuildSummary()
        {
            var traceIdStr = TraceId is { } tid && tid != default ? tid.ToString() : null;
            if (_spans.IsEmpty)
            {
                return new PlaygroundRunSpanSummary(traceIdStr, []);
            }

            var orderedNames = new List<string>();
            var stats = new Dictionary<string, (int Count, double TotalMs, double MaxMs, int Errors)>(StringComparer.Ordinal);

            foreach (var (name, durationMs, isError) in _spans)
            {
                if (!stats.TryGetValue(name, out var prev))
                {
                    orderedNames.Add(name);
                    stats[name] = (1, durationMs, durationMs, isError ? 1 : 0);
                }
                else
                {
                    stats[name] = (
                        prev.Count + 1,
                        prev.TotalMs + durationMs,
                        Math.Max(prev.MaxMs, durationMs),
                        prev.Errors + (isError ? 1 : 0));
                }
            }

            var stages = orderedNames
                .Select((name, index) => (
                    Name: name,
                    EncounterOrder: index,
                    PreferredRank: PreferredOrder.GetValueOrDefault(name, int.MaxValue),
                    Stat: stats[name]))
                .OrderBy(x => x.PreferredRank)
                .ThenBy(x => x.EncounterOrder)
                .Select(x => new PlaygroundSpanStageSummary(
                    Name: x.Name,
                    Count: x.Stat.Count,
                    DurationMs: Math.Round(x.Stat.TotalMs, 3, MidpointRounding.AwayFromZero),
                    MaxMs: Math.Round(x.Stat.MaxMs, 3, MidpointRounding.AwayFromZero),
                    Errors: x.Stat.Errors))
                .ToList();

            return new PlaygroundRunSpanSummary(traceIdStr, stages);
        }
    }

    private sealed class AmbientReset(AsyncLocal<RunScope?> slot, RunScope? prior) : IDisposable
    {
        public void Dispose() => slot.Value = prior;
    }

    private sealed class NoopDisposable : IDisposable
    {
        public static readonly NoopDisposable Instance = new();
        public void Dispose() { }
    }
}
