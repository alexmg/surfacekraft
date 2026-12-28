using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AGUI.Abstractions;
using AGUI.Server;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.A2ui.Playground.Catalogs;
using Surfacekraft.A2ui.Playground.Mcp;
using Surfacekraft.A2ui.Playground.Providers;
using Surfacekraft.IntelligentUi;
using Surfacekraft.IntelligentUi.Hosting.AgUi;

namespace Surfacekraft.A2ui.Playground.Agent;

/// <summary>
/// Hybrid Playground AG-UI agent composing <see cref="A2uiPlaygroundAgent"/>, <see cref="IntelligentUiWidgetAguiAgent"/>,
/// a dedicated isolated <c>mcp-apps</c> rail, and plain-text responses behind <see cref="IntelligentUiAguiAgent"/>.
/// Defaults to A2UI when <c>forwardedProps.rail</c> is omitted for full backwards compatibility,
/// isolates <c>ui://</c> MCP App tools strictly to <c>rail="mcp-apps"</c> and <c>rail="auto"</c>,
/// switches directly to Intelligent UI widgets when <c>rail="intelligent-ui"</c> (or legacy wire alias <c>rail="open-gen-ui"</c>),
/// and uses <see cref="ChatClientPresentationRouter"/> when <c>rail="auto"</c>.
/// </summary>
public sealed class PlaygroundIntelligentUiAgent : IntelligentUiAguiAgent
{
    private readonly IChatClient _chatClient;
    private readonly CatalogService _catalogService;
    private readonly IMcpServerRegistry _mcpRegistry;
    private readonly ActiveRunRegistry _runRegistry;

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
        _chatClient = chatClient;
        _catalogService = catalogService;
        _mcpRegistry = mcpRegistry;
        _runRegistry = runRegistry;
    }

    protected override async IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        RunAgentInput? runInput = null;
        if (options is ChatClientAgentRunOptions { ChatOptions: { } runChatOptions })
        {
            runChatOptions.TryGetRunAgentInput(out runInput);
        }

        if (string.Equals(ResolveRawRail(runInput), "mcp-apps", StringComparison.Ordinal))
        {
            var historyList = messages.ToList();
            await foreach (var update in RunMcpAppsStreamingAsync(runInput, historyList, cancellationToken)
                .ConfigureAwait(false))
            {
                yield return update;
            }

            yield break;
        }

        await foreach (var update in base.RunCoreStreamingAsync(messages, session, options, cancellationToken)
            .ConfigureAwait(false))
        {
            yield return update;
        }
    }

    private async IAsyncEnumerable<AgentResponseUpdate> RunMcpAppsStreamingAsync(
        RunAgentInput? runInput,
        IReadOnlyList<ChatMessage> historyMessages,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var threadId = runInput?.ThreadId ?? Guid.NewGuid().ToString("N");
        var runId = runInput?.RunId ?? Guid.NewGuid().ToString("N");
        var latestUserPrompt = AguiConversationInspector.ExtractLatestUserText(runInput, historyMessages, 2000);

        yield return A2uiSurfaceEmitter.CustomEvent(
            IntelligentUiConstants.RoutingEventName,
            new JsonObject
            {
                ["mode"] = "mcp_apps",
                ["visualization"] = "mcp_app",
                ["confidence"] = 1.0,
                ["source"] = "explicit",
                ["elapsedMs"] = 0,
            });

        using var runRegistration = _runRegistry.Register(threadId, runId, cancellationToken);
        var ct = runRegistration.Token;

        var catalogId = _catalogService.ResolveProfile(ExtractCatalogId(runInput)).Catalog.CatalogId;
        var toolset = _mcpRegistry.GetActiveToolset(catalogId, includeMcpApps: true);
        var systemPrompt = BuildMcpAppsSystemPrompt(toolset);

        var conversation = new List<ChatMessage>
        {
            new(ChatRole.System, systemPrompt),
        };

        var summary = AguiConversationInspector.BuildConversationSummary(
            runInput,
            historyMessages,
            A2uiSurfaceEnvelopeOptions.DefaultActivityType,
            12,
            2000);

        if (!string.IsNullOrWhiteSpace(summary) &&
            !string.Equals(summary.Trim(), $"user: {latestUserPrompt.Trim()}", StringComparison.Ordinal))
        {
            conversation.Add(new ChatMessage(ChatRole.System, $"Recent conversation:\n{summary}"));
        }

        conversation.Add(new ChatMessage(
            ChatRole.User,
            string.IsNullOrWhiteSpace(latestUserPrompt) ? "Hello." : latestUserPrompt));

        var chatOptions = new ChatOptions();
        ApplyPlaygroundModelAndMcpTools(runInput, chatOptions, _catalogService, _mcpRegistry, includeMcpApps: true);

        var enumerator = _chatClient
            .GetStreamingResponseAsync(conversation, chatOptions, ct)
            .GetAsyncEnumerator(ct);

        string? activeReasoningId = null;
        string? activeTextMessageId = null;

        try
        {
            while (true)
            {
                bool hasNext;
                try
                {
                    hasNext = await enumerator.MoveNextAsync().ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    yield break;
                }

                if (!hasNext)
                {
                    break;
                }

                foreach (var content in enumerator.Current.Contents)
                {
                    if (content is TextReasoningContent reasoning && !string.IsNullOrEmpty(reasoning.Text))
                    {
                        activeTextMessageId = null;
                        if (activeReasoningId is null)
                        {
                            activeReasoningId = $"reason-{Guid.NewGuid().ToString("N")[..12]}";
                            yield return A2uiSurfaceEmitter.ReasoningStart(activeReasoningId);
                            yield return A2uiSurfaceEmitter.ReasoningMessageStart(activeReasoningId);
                        }

                        yield return A2uiSurfaceEmitter.ReasoningMessageContent(activeReasoningId, reasoning.Text);
                    }
                    else if (content is TextContent text && !string.IsNullOrEmpty(text.Text))
                    {
                        if (activeReasoningId is not null)
                        {
                            yield return A2uiSurfaceEmitter.ReasoningMessageEnd(activeReasoningId);
                            yield return A2uiSurfaceEmitter.ReasoningEnd(activeReasoningId);
                            activeReasoningId = null;
                        }

                        activeTextMessageId ??= $"msg-{Guid.NewGuid().ToString("N")[..16]}";
                        yield return A2uiSurfaceEmitter.Text(text.Text, activeTextMessageId);
                    }
                }
            }
        }
        finally
        {
            await enumerator.DisposeAsync().ConfigureAwait(false);
        }

        if (activeReasoningId is not null)
        {
            yield return A2uiSurfaceEmitter.ReasoningMessageEnd(activeReasoningId);
            yield return A2uiSurfaceEmitter.ReasoningEnd(activeReasoningId);
        }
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
            return $"Active A2UI catalog '{profile.Catalog.CatalogId}' ({profile.Catalog.Components.Count} components covering dashboards, tables, forms, cards, standard charts, and maps).";
        },
        ConfigureTextChatOptions = (runInput, chatOptions) =>
            ApplyPlaygroundModelAndMcpTools(
                runInput,
                chatOptions,
                catalogService,
                mcpRegistry,
                includeMcpApps: ShouldAttachMcpAppTools(runInput)),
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
            "mcp-apps" or "text" => PresentationMode.Text,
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
