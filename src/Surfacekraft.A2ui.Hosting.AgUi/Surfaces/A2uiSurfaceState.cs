using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Reduced snapshot of a surface's components (in insertion order) and data model extracted from
/// a sequence of A2UI operations.
/// </summary>
public sealed record A2uiSurfaceState(List<JsonObject> Components, JsonObject DataModel);
