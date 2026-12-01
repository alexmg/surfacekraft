
namespace A2ui.Hosting.AGUI;

/// <summary>
/// Result of normalizing component IDs and decompiling A2UI JSON operations to Express DSL.
/// </summary>
public sealed record ExpressDecompileResult(string Express, int Renamed);
