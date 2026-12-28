using System.Text;
using Surfacekraft.A2ui.AgentSdk.A2a;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.IntelligentUi;

namespace Surfacekraft.A2ui.AgentSdk.AgentFramework;

/// <summary>
/// Unified fluent builder for Microsoft Agent Framework apps composing A2UI, Open Intelligent UI,
/// and MCP Apps (SEP-1865) rails from a single builder.
/// </summary>
public sealed class SurfacekraftAgentBuilder
{
    private readonly A2uiAgentBuilder _a2ui = new();
    private readonly List<string> _intelligentUiHostFunctions = [];
    private readonly List<string> _mcpAppToolHints = [];

    private bool _a2uiEnabled;
    private bool _intelligentUiEnabled;
    private string? _intelligentUiDesignSkill;
    private bool _mcpAppsEnabled;
    private string? _mcpAppsServerSummary;
    private string? _routingGuidance;
    private IPresentationRouter? _presentationRouter;

    /// <summary>Enables and configures the A2UI rail using <see cref="A2uiAgentBuilder"/>.</summary>
    public SurfacekraftAgentBuilder WithA2ui(Action<A2uiAgentBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        _a2uiEnabled = true;
        configure(_a2ui);
        return this;
    }

    /// <summary>Enables the Open Intelligent UI sandboxed widget rail with optional design skill and host function names.</summary>
    public SurfacekraftAgentBuilder WithIntelligentUi(
        string? designSkill = null,
        IEnumerable<string>? hostFunctions = null)
    {
        _intelligentUiEnabled = true;
        _intelligentUiDesignSkill = string.IsNullOrWhiteSpace(designSkill) ? null : designSkill.Trim();
        _intelligentUiHostFunctions.Clear();
        if (hostFunctions is not null)
        {
            foreach (var fn in hostFunctions)
            {
                if (!string.IsNullOrWhiteSpace(fn))
                {
                    _intelligentUiHostFunctions.Add(fn.Trim());
                }
            }
        }

        return this;
    }

    /// <summary>Enables the MCP Apps (SEP-1865) rail with optional tool hints and server summary.</summary>
    public SurfacekraftAgentBuilder WithMcpApps(
        IEnumerable<string>? toolHints = null,
        string? serverSummary = null)
    {
        _mcpAppsEnabled = true;
        _mcpAppsServerSummary = string.IsNullOrWhiteSpace(serverSummary) ? null : serverSummary.Trim();
        _mcpAppToolHints.Clear();
        if (toolHints is not null)
        {
            foreach (var hint in toolHints)
            {
                if (!string.IsNullOrWhiteSpace(hint))
                {
                    _mcpAppToolHints.Add(hint.Trim());
                }
            }
        }

        return this;
    }

    /// <summary>Sets custom presentation routing guidance describing when to pick each UI rail.</summary>
    public SurfacekraftAgentBuilder WithPresentationGuidance(string guidance)
    {
        _routingGuidance = string.IsNullOrWhiteSpace(guidance) ? null : guidance.Trim();
        return this;
    }

    /// <summary>
    /// Sets the <see cref="IPresentationRouter"/> that picks Text, A2UI, Intelligent UI, or MCP Apps per turn, so the same
    /// builder supplies the router when the host constructs its hybrid agent (read it back via <see cref="PresentationRouter"/>).
    /// </summary>
    public SurfacekraftAgentBuilder WithPresentationRouter(IPresentationRouter router)
    {
        ArgumentNullException.ThrowIfNull(router);
        _presentationRouter = router;
        return this;
    }

    /// <summary>Gets the router configured with <see cref="WithPresentationRouter"/>, if any.</summary>
    public IPresentationRouter? PresentationRouter => _presentationRouter;

    /// <summary>Gets whether the A2UI rail is enabled.</summary>
    public bool IsA2uiEnabled => _a2uiEnabled;

    /// <summary>Gets whether the Open Intelligent UI rail is enabled.</summary>
    public bool IsIntelligentUiEnabled => _intelligentUiEnabled;

    /// <summary>Gets whether the MCP Apps rail is enabled.</summary>
    public bool IsMcpAppsEnabled => _mcpAppsEnabled;

    /// <summary>
    /// Builds a unified multi-rail system prompt combining all enabled rails (A2UI, Open Intelligent UI,
    /// and MCP Apps) with concise presentation routing guidance.
    /// </summary>
    public string BuildSystemPrompt()
    {
        if (!_a2uiEnabled && !_intelligentUiEnabled && !_mcpAppsEnabled)
        {
            throw new InvalidOperationException(
                "Enable at least one UI rail via WithA2ui, WithIntelligentUi, or WithMcpApps before calling BuildSystemPrompt.");
        }

        var sb = new StringBuilder();
        if (_a2uiEnabled)
        {
            sb.AppendLine(_a2ui.BuildSystemPrompt().TrimEnd());
        }

        if (_intelligentUiEnabled)
        {
            if (sb.Length > 0) sb.AppendLine();
            sb.AppendLine("## Open Intelligent UI Rail");
            sb.AppendLine("Use `generateSandboxedUi` when an interactive chart, diagram, simulator, or bespoke visual tool best answers the user.");
            if (!string.IsNullOrWhiteSpace(_intelligentUiDesignSkill))
            {
                sb.AppendLine(_intelligentUiDesignSkill);
            }

            if (_intelligentUiHostFunctions.Count > 0)
            {
                sb.Append("Host functions available via `Websandbox.connection.remote.*`: ")
                    .AppendLine(string.Join(", ", _intelligentUiHostFunctions));
            }
        }

        if (_mcpAppsEnabled)
        {
            if (sb.Length > 0) sb.AppendLine();
            sb.AppendLine("## MCP Apps Rail (SEP-1865)");
            sb.AppendLine("Prefer connected MCP App tools when an external MCP server provides a dedicated interactive UI resource (`ui://`).");
            if (!string.IsNullOrWhiteSpace(_mcpAppsServerSummary))
            {
                sb.AppendLine(_mcpAppsServerSummary);
            }

            if (_mcpAppToolHints.Count > 0)
            {
                sb.Append("Connected MCP App tools: ").AppendLine(string.Join(", ", _mcpAppToolHints));
            }
        }

        if (!string.IsNullOrWhiteSpace(_routingGuidance))
        {
            if (sb.Length > 0) sb.AppendLine();
            sb.AppendLine("## Presentation Routing");
            sb.AppendLine(_routingGuidance);
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Returns the A2A AgentCard extension descriptors corresponding to every enabled rail on this builder.
    /// </summary>
    public IReadOnlyList<A2uiAgentExtension> BuildA2aExtensions()
    {
        var extensions = new List<A2uiAgentExtension>();
        if (_a2uiEnabled)
        {
            var catalogs = _a2ui.GetCatalogs();
            var catalogIds = catalogs.Count > 0
                ? catalogs.Select(static c => c.Catalog.CatalogId).ToList()
                : null;
            extensions.Add(A2uiA2a.GetA2uiAgentExtension(
                _a2ui.GetA2uiVersion(),
                _a2ui.GetAcceptsInlineCatalogs(),
                catalogIds));
        }

        if (_intelligentUiEnabled)
        {
            extensions.Add(IntelligentUiA2a.GetAgentExtension(
                _intelligentUiHostFunctions.Count > 0 ? _intelligentUiHostFunctions : null));
        }

        if (_mcpAppsEnabled)
        {
            extensions.Add(McpAppsA2a.GetAgentExtension());
        }

        return extensions;
    }
}
