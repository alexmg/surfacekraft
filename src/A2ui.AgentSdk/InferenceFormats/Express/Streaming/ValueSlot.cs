using System.Text.Json.Nodes;
using A2ui.AgentSdk.InferenceFormats.Shared;

namespace A2ui.AgentSdk.InferenceFormats.Express;

internal sealed record ValueSlot(JsonObject Schema, CatalogSchemaHelper Helper);
