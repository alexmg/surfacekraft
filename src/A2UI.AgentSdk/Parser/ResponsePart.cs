using System.Text.Json.Nodes;

namespace A2UI.AgentSdk.Parser;

public sealed record ResponsePart(string Text = "", JsonArray? A2uiJson = null);
