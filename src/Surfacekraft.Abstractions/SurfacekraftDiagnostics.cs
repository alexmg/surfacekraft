namespace Surfacekraft.Abstractions;

/// <summary>
/// Shared OpenTelemetry <see cref="System.Diagnostics.ActivitySource"/> and
/// <see cref="System.Diagnostics.Metrics.Meter"/> names emitted across all Surfacekraft packages
/// (A2UI, Open Intelligent UI, and MCP Apps).
/// </summary>
public static class SurfacekraftDiagnostics
{
    /// <summary>ActivitySource and Meter name for <c>Surfacekraft.A2ui.AgentSdk</c> and <c>Surfacekraft.A2ui.Extensions.AI</c>.</summary>
    public const string A2uiSourceName = "Surfacekraft.A2ui.AgentSdk";

    /// <summary>ActivitySource and Meter name for <c>Surfacekraft.IntelligentUi</c> and <c>Surfacekraft.IntelligentUi.Hosting.AgUi</c>.</summary>
    public const string IntelligentUiSourceName = "Surfacekraft.IntelligentUi";

    /// <summary>ActivitySource and Meter name for <c>Surfacekraft.McpApps</c> and <c>Surfacekraft.McpApps.Hosting.AgUi</c>.</summary>
    public const string McpAppsSourceName = "Surfacekraft.McpApps";

    /// <summary>All Surfacekraft OpenTelemetry <see cref="System.Diagnostics.ActivitySource"/> names.</summary>
    public static IReadOnlyList<string> AllActivitySourceNames { get; } =
    [
        A2uiSourceName,
        IntelligentUiSourceName,
        McpAppsSourceName,
    ];

    /// <summary>All Surfacekraft OpenTelemetry <see cref="System.Diagnostics.Metrics.Meter"/> names.</summary>
    public static IReadOnlyList<string> AllMeterNames { get; } =
    [
        A2uiSourceName,
        IntelligentUiSourceName,
        McpAppsSourceName,
    ];
}
