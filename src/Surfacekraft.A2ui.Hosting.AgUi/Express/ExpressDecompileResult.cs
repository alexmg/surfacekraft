
namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Result of normalizing component IDs and decompiling A2UI JSON operations to Express DSL.
/// </summary>
public sealed record ExpressDecompileResult(string Express, int Renamed);
