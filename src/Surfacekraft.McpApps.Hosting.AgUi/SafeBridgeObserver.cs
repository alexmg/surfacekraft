using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Surfacekraft.McpApps.Hosting.AgUi;

/// <summary>
/// Wraps a user-supplied <see cref="IMcpAppBridgeObserver"/> so an observer exception can never fail or
/// short-circuit a mediated bridge request.
/// </summary>
internal sealed class SafeBridgeObserver(IMcpAppBridgeObserver inner, ILogger logger) : IMcpAppBridgeObserver
{
    public static List<IMcpAppBridgeObserver> WrapAll(
        IEnumerable<IMcpAppBridgeObserver> observers,
        ILoggerFactory? loggerFactory)
    {
        var logger = loggerFactory?.CreateLogger<SafeBridgeObserver>() ?? (ILogger)NullLogger.Instance;
        return [.. observers.Select(o => (IMcpAppBridgeObserver)new SafeBridgeObserver(o, logger))];
    }

    public void OnAppLaunched(McpAppInvocationRecord record) =>
        Invoke(() => inner.OnAppLaunched(record));

    public void OnBridgeDecision(
        string appId,
        string method,
        string serverId,
        string? toolOrResource,
        string decision,
        string? reason = null) =>
        Invoke(() => inner.OnBridgeDecision(appId, method, serverId, toolOrResource, decision, reason));

    public void OnToolCallExecuted(
        string appId,
        string serverId,
        string toolName,
        bool isError,
        TimeSpan elapsed) =>
        Invoke(() => inner.OnToolCallExecuted(appId, serverId, toolName, isError, elapsed));

    private void Invoke(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "An IMcpAppBridgeObserver threw and was ignored.");
        }
    }
}
