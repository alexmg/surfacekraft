using System.Text.Json;
using AGUI.Abstractions;
using Microsoft.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.A2ui.Playground.Catalogs;
using Surfacekraft.A2ui.Playground.Mcp;
using Surfacekraft.A2ui.Playground.Providers;
using Surfacekraft.IntelligentUi;

namespace Surfacekraft.A2ui.Playground.Agent;

/// <summary>
/// Hybrid Playground AG-UI agent composing <see cref="A2uiPlaygroundAgent"/>, <see cref="IntelligentUiWidgetAguiAgent"/>,
/// and plain-text responses behind <see cref="IntelligentUiAguiAgent"/>.
/// Defaults to A2UI when <c>forwardedProps.rail</c> is omitted for full backwards compatibility,
/// switches directly to Intelligent UI widgets when <c>rail="intelligent-ui"</c> (or legacy wire alias <c>rail="open-gen-ui"</c>), and uses
/// <see cref="ChatClientPresentationRouter"/> when <c>rail="auto"</c>.
/// </summary>
public sealed class PlaygroundIntelligentUiAgent : IntelligentUiAguiAgent
{
    public PlaygroundIntelligentUiAgent(
        A2uiPlaygroundAgent a2uiAgent,
        IChatClient chatClient,
        CatalogService catalogService,
        IMcpServerRegistry mcpRegistry,
        ActiveRunRegistry runRegistry,
        ILoggerFactory loggerFactory)
        : base(
            a2uiAgent,
            CreateWidgetAgent(chatClient, catalogService, mcpRegistry, runRegistry, loggerFactory),
            chatClient,
            CreateRouter(chatClient, loggerFactory),
            CreateOptions(catalogService, mcpRegistry),
            runRegistry,
            loggerFactory)
    {
    }

    private static IntelligentUiWidgetAguiAgent CreateWidgetAgent(
        IChatClient chatClient,
        CatalogService catalogService,
        IMcpServerRegistry mcpRegistry,
        ActiveRunRegistry runRegistry,
        ILoggerFactory loggerFactory)
    {
        var options = new IntelligentUiWidgetAguiAgentOptions
        {
            Name = "default",
            Description = "Surfacekraft Playground Intelligent UI Widget Agent",
            EmitToolCallEvents = false,
            ValidateOutput = true,
            MaxValidationRetries = 1,
            ConfigureChatOptions = (runInput, chatOptions) =>
                ApplyPlaygroundModelAndMcpTools(runInput, chatOptions, catalogService, mcpRegistry),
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
                var requestedModel = A2uiPlaygroundAgent.ExtractRequestedModelId(context.RunInput);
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
        Description = "Surfacekraft Playground Intelligent UI Agent (Text + A2UI + Intelligent UI Widgets)",
        EmitRoutingEvent = true,
        StickyA2uiSurfaceUpdates = true,
        ExplicitModeResolver = ResolvePlaygroundRail,
        CatalogSummaryResolver = runInput =>
        {
            var profile = catalogService.ResolveProfile(ExtractCatalogId(runInput));
            return $"Active A2UI catalog '{profile.Catalog.CatalogId}' ({profile.Catalog.Components.Count} components covering dashboards, tables, forms, cards, standard charts, and maps).";
        },
        ConfigureTextChatOptions = (runInput, chatOptions) =>
            ApplyPlaygroundModelAndMcpTools(runInput, chatOptions, catalogService, mcpRegistry),
    };

    internal static PresentationMode? ResolvePlaygroundRail(RunAgentInput? runInput)
    {
        if (runInput?.ForwardedProperties is not { ValueKind: JsonValueKind.Object } root ||
            !root.TryGetProperty("rail", out var railProp) ||
            railProp.ValueKind != JsonValueKind.String)
        {
            // Default to A2UI when no rail is specified so existing Playground callers and tests are unchanged.
            return PresentationMode.A2ui;
        }

        var raw = railProp.GetString()?.Trim().ToLowerInvariant();
        return raw switch
        {
            "auto" => null,
            "intelligent-ui" or "intelligent_ui" or "open-gen-ui" or "open_generative_ui" or "open-generative-ui" or "opengenui" => PresentationMode.IntelligentUi,
            "text" => PresentationMode.Text,
            _ => PresentationMode.A2ui,
        };
    }

    private static void ApplyPlaygroundModelAndMcpTools(
        RunAgentInput? runInput,
        ChatOptions chatOptions,
        CatalogService catalogService,
        IMcpServerRegistry mcpRegistry)
    {
        var requestedModel = A2uiPlaygroundAgent.ExtractRequestedModelId(runInput);
        if (!string.IsNullOrWhiteSpace(requestedModel))
        {
            chatOptions.AdditionalProperties ??= [];
            chatOptions.AdditionalProperties[ModelProviderRoutingChatClient.ProviderIdPropertyKey] = requestedModel;
        }

        var catalogId = catalogService.ResolveProfile(ExtractCatalogId(runInput)).Catalog.CatalogId;
        var toolset = mcpRegistry.GetActiveToolset(catalogId);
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
