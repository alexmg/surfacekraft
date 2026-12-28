using System.Text;
using System.Text.Json;
using AGUI.Abstractions;
using Microsoft.Extensions.AI;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.A2ui.Playground.Catalogs;
using Surfacekraft.A2ui.Playground.Mcp;
using Surfacekraft.A2ui.Playground.Providers;
using Surfacekraft.A2ui.Playground.Telemetry;
using Surfacekraft.Abstractions;
using Surfacekraft.IntelligentUi;
using Surfacekraft.IntelligentUi.Hosting.AgUi;
using Surfacekraft.McpApps;

namespace Surfacekraft.A2ui.Playground.Agent;

/// <summary>
/// Hybrid Playground AG-UI agent composing <see cref="A2uiPlaygroundAgent"/>, <see cref="IntelligentUiWidgetAguiAgent"/>,
/// first-class MCP Apps (<see cref="PresentationMode.McpApp"/>), and plain-text responses directly via
/// <see cref="IntelligentUiAguiAgent"/>.
/// Defaults to A2UI when <c>forwardedProps.rail</c> is omitted for full backwards compatibility,
/// isolates <c>ui://</c> MCP App tools strictly to <c>rail="mcp-apps"</c> and <c>rail="auto"</c>,
/// switches directly to Intelligent UI widgets when <c>rail="intelligent-ui"</c> (or legacy alias <c>rail="open-gen-ui"</c>),
/// and uses <see cref="ChatClientPresentationRouter"/> when <c>rail="auto"</c>.
/// </summary>
public sealed class PlaygroundIntelligentUiAgent : IntelligentUiAguiAgent
{
    public PlaygroundIntelligentUiAgent(
        A2uiPlaygroundAgent a2uiAgent,
        IChatClient chatClient,
        CatalogService catalogService,
        IMcpServerRegistry mcpRegistry,
        ActiveRunRegistry runRegistry,
        ILoggerFactory loggerFactory,
        IntelligentUiHostFunctionRegistry? hostFunctions = null)
        : base(
            a2uiAgent,
            CreateWidgetAgent(chatClient, catalogService, mcpRegistry, runRegistry, loggerFactory, hostFunctions),
            chatClient,
            CreateRouter(chatClient, loggerFactory),
            CreateOptions(catalogService, mcpRegistry),
            runRegistry,
            loggerFactory)
    {
    }

    private static string BuildMcpAppsSystemPrompt(McpActiveToolset toolset)
    {
        var sb = new StringBuilder();
        sb.AppendLine("You are running in the isolated Surfacekraft MCP Apps lab.");
        sb.AppendLine("- Prefer calling the attached MCP App tools whenever the user asks for an action or view covered by an MCP server.");
        sb.AppendLine("- When a UI-backed MCP App tool executes, the host automatically renders its interactive ui:// iframe app alongside your reply.");
        sb.AppendLine("- Do NOT emit <a2ui>, <a2ui-json>, or raw HTML blocks. Reply with a concise 1-2 sentence plain-text summary grounded in the tool output.");

        if (toolset.ActiveServers.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("CONNECTED MCP SERVERS & TOOLS");
            foreach (var server in toolset.ActiveServers)
            {
                var previewTools = server.ExposedToolNames.Take(16).ToList();
                var suffix = server.ExposedToolNames.Count > previewTools.Count
                    ? $", ... (+{server.ExposedToolNames.Count - previewTools.Count} more)"
                    : string.Empty;
                sb.Append($"- Server \"{server.Name}\" ({server.Id}): tools [{string.Join(", ", previewTools)}{suffix}]");
                if (!string.IsNullOrWhiteSpace(server.Instructions))
                {
                    sb.Append($" — Instructions: {server.Instructions}");
                }

                sb.AppendLine();
            }
        }
        else
        {
            sb.AppendLine();
            sb.AppendLine("No MCP servers are currently connected. Let the user know they can connect an MCP App server (such as samples/getting-started/08-McpAppsServer) from the MCP Servers drawer.");
        }

        return sb.ToString().TrimEnd();
    }

    private static IntelligentUiWidgetAguiAgent CreateWidgetAgent(
        IChatClient chatClient,
        CatalogService catalogService,
        IMcpServerRegistry mcpRegistry,
        ActiveRunRegistry runRegistry,
        ILoggerFactory loggerFactory,
        IntelligentUiHostFunctionRegistry? hostFunctions)
    {
        var options = new IntelligentUiWidgetAguiAgentOptions
        {
            Name = "default",
            Description = "Surfacekraft Playground Intelligent UI Widget Agent",
            EmitToolCallEvents = false,
            ValidateOutput = true,
            MaxValidationRetries = 1,
            RetryOnStreamedValidationError = true,
            CspOptions = new IntelligentUiCspOptions(),
            HostFunctions = hostFunctions,
            RecallPriorWidgetSourceOnEdit = true,
            RunObserverFactory = _ => new PlaygroundIntelligentUiObserver(),
            ConfigureChatOptions = (runInput, chatOptions) =>
                ApplyPlaygroundModelAndMcpTools(
                    runInput,
                    chatOptions,
                    catalogService,
                    mcpRegistry,
                    includeMcpApps: ShouldAttachMcpAppTools(runInput)),
        };

        return new IntelligentUiWidgetAguiAgent(chatClient, options, runRegistry, loggerFactory);
    }

    private static IPresentationRouter CreateRouter(IChatClient chatClient, ILoggerFactory loggerFactory) =>
        new ChatClientPresentationRouter(
            chatClient,
            fallbackMode: PresentationMode.A2ui,
            loggerFactory: loggerFactory,
            configureChatOptions: (context, chatOptions) =>
            {
                var requestedModel = A2uiPlaygroundAgent.ExtractRequestedModelId(context.GetRunAgentInput());
                if (!string.IsNullOrWhiteSpace(requestedModel))
                {
                    chatOptions.AdditionalProperties ??= [];
                    chatOptions.AdditionalProperties[ModelProviderRoutingChatClient.ProviderIdPropertyKey] = requestedModel;
                }
            });

    private static IntelligentUiAguiAgentOptions CreateOptions(
        CatalogService catalogService,
        IMcpServerRegistry mcpRegistry) => new()
    {
        Name = "default",
        Description = "Surfacekraft Playground Intelligent UI Agent (Text + A2UI + Intelligent UI Widgets + MCP Apps)",
        EmitRoutingEvent = true,
        StickyA2uiSurfaceUpdates = true,
        ExplicitModeResolver = ResolvePlaygroundRail,
        CatalogSummaryResolver = runInput =>
        {
            var profile = catalogService.ResolveProfile(ExtractCatalogId(runInput));
            return A2uiCatalogSummaryBuilder.Build(profile.Catalog);
        },
        McpAppToolsResolver = runInput =>
        {
            if (!ShouldAttachMcpAppTools(runInput))
            {
                return [];
            }

            var catalogId = catalogService.ResolveProfile(ExtractCatalogId(runInput)).Catalog.CatalogId;
            var toolset = mcpRegistry.GetActiveToolset(catalogId, includeMcpApps: true);
            return toolset.Tools
                .OfType<McpAppToolWrapper>()
                .Select(static w => new McpAppRoutingToolHint(w.Name, w.Description, w.ServerName))
                .ToList();
        },
        McpAppSystemPromptResolver = runInput =>
        {
            var catalogId = catalogService.ResolveProfile(ExtractCatalogId(runInput)).Catalog.CatalogId;
            var toolset = mcpRegistry.GetActiveToolset(catalogId, includeMcpApps: true);
            return BuildMcpAppsSystemPrompt(toolset);
        },
        ConfigureTextChatOptions = (runInput, chatOptions) =>
            ApplyPlaygroundModelAndMcpTools(
                runInput,
                chatOptions,
                catalogService,
                mcpRegistry,
                includeMcpApps: ShouldAttachMcpAppTools(runInput)),
        ConfigureMcpAppChatOptions = (runInput, chatOptions) =>
            ApplyPlaygroundModelAndMcpTools(
                runInput,
                chatOptions,
                catalogService,
                mcpRegistry,
                includeMcpApps: true),
        McpAppCollisionPolicy = McpAppCollisionPolicy.PreferMcpApp,
    };

    internal static string ResolveRawRail(RunAgentInput? runInput)
    {
        if (runInput?.ForwardedProperties is not { ValueKind: JsonValueKind.Object } root ||
            !root.TryGetProperty("rail", out var railProp) ||
            railProp.ValueKind != JsonValueKind.String)
        {
            return "a2ui";
        }

        return railProp.GetString()?.Trim().ToLowerInvariant() switch
        {
            "auto" => "auto",
            "intelligent-ui" or "intelligent_ui" or "open-gen-ui" or "open_generative_ui" or "open-generative-ui" or "opengenui" => "intelligent-ui",
            "mcp-apps" or "mcp_apps" or "mcpapps" => "mcp-apps",
            "text" => "text",
            _ => "a2ui",
        };
    }

    /// <summary>
    /// Enforces strict rail isolation: <c>ui://</c> MCP App tools are attached only in <c>mcp-apps</c>
    /// and <c>auto</c> modes so pure <c>a2ui</c> and <c>intelligent-ui</c> runs never collide with MCP Apps.
    /// </summary>
    internal static bool ShouldAttachMcpAppTools(RunAgentInput? runInput) =>
        ResolveRawRail(runInput) is "mcp-apps" or "auto";

    internal static PresentationMode? ResolvePlaygroundRail(RunAgentInput? runInput) =>
        ResolveRawRail(runInput) switch
        {
            "auto" => null,
            "intelligent-ui" => PresentationMode.IntelligentUi,
            "mcp-apps" => PresentationMode.McpApp,
            "text" => PresentationMode.Text,
            _ => PresentationMode.A2ui,
        };

    private static void ApplyPlaygroundModelAndMcpTools(
        RunAgentInput? runInput,
        ChatOptions chatOptions,
        CatalogService catalogService,
        IMcpServerRegistry mcpRegistry,
        bool includeMcpApps)
    {
        var requestedModel = A2uiPlaygroundAgent.ExtractRequestedModelId(runInput);
        if (!string.IsNullOrWhiteSpace(requestedModel))
        {
            chatOptions.AdditionalProperties ??= [];
            chatOptions.AdditionalProperties[ModelProviderRoutingChatClient.ProviderIdPropertyKey] = requestedModel;
        }

        var catalogId = catalogService.ResolveProfile(ExtractCatalogId(runInput)).Catalog.CatalogId;
        var toolset = mcpRegistry.GetActiveToolset(catalogId, includeMcpApps);
        if (toolset.Tools.Count > 0)
        {
            chatOptions.Tools ??= [];
            foreach (var tool in toolset.Tools)
            {
                chatOptions.Tools.Add(tool);
            }
        }
    }

    private static string? ExtractCatalogId(RunAgentInput? runInput)
    {
        if (runInput?.ForwardedProperties is { ValueKind: JsonValueKind.Object } root &&
            root.TryGetProperty("catalogId", out var catProp) &&
            catProp.ValueKind == JsonValueKind.String)
        {
            return catProp.GetString();
        }

        return null;
    }
}
