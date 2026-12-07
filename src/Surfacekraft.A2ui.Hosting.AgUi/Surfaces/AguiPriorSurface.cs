using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// A prior A2UI surface extracted from AG-UI conversation history for in-place follow-up updates.
/// </summary>
public sealed record AguiPriorSurface(string SurfaceId, List<JsonObject> Components, JsonObject DataModel);
