using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

internal sealed record ValueSlot(JsonObject Schema, CatalogSchemaHelper Helper);
