
namespace Surfacekraft.A2ui.AgentSdk.A2a;

/// <summary>
/// Represents an A2A AgentCard extension declaration advertising A2UI support.
/// </summary>
/// <param name="Uri">The versioned A2UI A2A extension URI.</param>
/// <param name="Description">Human-readable description of the extension capability.</param>
/// <param name="Params">Optional extension capability parameters (such as <c>supportedCatalogIds</c> or <c>acceptsInlineCatalogs</c>).</param>
public sealed record A2uiAgentExtension(string Uri, string Description, IReadOnlyDictionary<string, object>? Params = null);
