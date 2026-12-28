namespace Surfacekraft.McpApps.Tests;

/// <summary>Deterministic <see cref="TimeProvider"/> for TTL tests.</summary>
internal sealed class ManualClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan delta) => _now = _now.Add(delta);
}
