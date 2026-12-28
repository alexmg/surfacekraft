using AwesomeAssertions;
using Surfacekraft.Abstractions;

namespace Surfacekraft.McpApps.Tests;

public sealed class BoundedStoreTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Map_NeverExceedsCap_EvenWhenEntriesLeaveByRemovalAndExpiry()
    {
        var clock = new ManualClock(Start);
        var map = new BoundedExpiringMap<int, string>(maxEntries: 8, clock);

        for (var i = 0; i < 1_000; i++)
        {
            map.Set(i, $"v{i}", clock.GetUtcNow() + TimeSpan.FromMinutes(i % 3 == 0 ? 1 : 10));
            if (i % 2 == 0)
            {
                map.TryRemove(i);
            }

            if (i % 50 == 0)
            {
                clock.Advance(TimeSpan.FromMinutes(2));
            }

            map.Count.Should().BeLessThanOrEqualTo(8);
        }
    }

    [Fact]
    public void ResourceCache_RewrittenKeyAfterInvalidate_IsNotEvictedByItsStaleQueueSlot()
    {
        var cache = new InMemoryMcpAppResourceCache(maxEntries: 2, entryTtl: TimeSpan.FromHours(1));
        var snapshot = Snapshot();

        cache.Set("srv", "ui://a", snapshot);
        cache.Invalidate("srv", "ui://a");
        cache.Set("srv", "ui://b", snapshot);
        cache.Set("srv", "ui://a", snapshot);
        cache.Set("srv", "ui://c", snapshot);

        // Oldest live entry (b) is evicted; the freshly rewritten a and the newest c survive.
        cache.TryGet("srv", "ui://b", out _).Should().BeFalse();
        cache.TryGet("srv", "ui://a", out _).Should().BeTrue();
        cache.TryGet("srv", "ui://c", out _).Should().BeTrue();
    }

    [Fact]
    public void TokenStore_ConsumedTokensDoNotCountAgainstTheCap()
    {
        var store = new InMemoryMcpAppConfirmationTokenStore(maxEntries: 4);

        for (var i = 0; i < 500; i++)
        {
            var consumed = store.Issue("app", null, "srv", "tool", "hash");
            store.TryConsume(consumed, "app", null, "srv", "tool", "hash").IsValid.Should().BeTrue();
        }

        var live = Enumerable.Range(0, 4).Select(_ => store.Issue("app", null, "srv", "tool", "hash")).ToList();
        live.Should().OnlyContain(t => store.TryConsume(t, "app", null, "srv", "tool", "hash").IsValid);
    }

    [Fact]
    public void TokenStore_EvictsOldestIssuedTokenOverCap()
    {
        var store = new InMemoryMcpAppConfirmationTokenStore(maxEntries: 2);
        var first = store.Issue("app", null, "srv", "tool", "hash");
        var second = store.Issue("app", null, "srv", "tool", "hash");
        var third = store.Issue("app", null, "srv", "tool", "hash");

        store.TryConsume(first, "app", null, "srv", "tool", "hash").Status
            .Should().Be(McpAppConfirmationValidationStatus.InvalidToken);
        store.TryConsume(second, "app", null, "srv", "tool", "hash").IsValid.Should().BeTrue();
        store.TryConsume(third, "app", null, "srv", "tool", "hash").IsValid.Should().BeTrue();
    }

    [Fact]
    public void Registry_ExpiredAndOverCapEntriesAreDroppedImmediately()
    {
        var clock = new ManualClock(Start);
        var registry = new InMemoryMcpAppHostRegistry(maxEntries: 2, entryTtl: TimeSpan.FromMinutes(5), timeProvider: clock);
        var snapshot = Snapshot();

        registry.Register(new McpAppInvocationRecord("a", "srv", "Srv", "t", snapshot, clock.GetUtcNow()));
        registry.Register(new McpAppInvocationRecord("b", "srv", "Srv", "t", snapshot, clock.GetUtcNow()));
        registry.Register(new McpAppInvocationRecord("c", "srv", "Srv", "t", snapshot, clock.GetUtcNow()));

        registry.TryGet("a", out _).Should().BeFalse();
        registry.TryGet("b", out _).Should().BeTrue();
        registry.TryGet("c", out _).Should().BeTrue();

        clock.Advance(TimeSpan.FromMinutes(6));
        registry.TryGet("b", out _).Should().BeFalse();
    }

    private static McpAppResourceSnapshot Snapshot() => new(
        "ui://demo/app.html",
        "<html></html>",
        McpAppConstants.HtmlMimeType,
        McpAppResourceMetadata.Empty,
        McpAppCspBuilder.Build(McpAppResourceMetadata.Empty));
}
