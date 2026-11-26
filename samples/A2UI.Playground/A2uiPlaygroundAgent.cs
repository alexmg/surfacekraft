using System.Text.Json;
using System.Text.Json.Nodes;
using A2UI.Extensions.AI;
using A2UI.Hosting.AGUI;
using A2UI.Hosting.CopilotKit;
using AGUI.Abstractions;
using Microsoft.Extensions.AI;

namespace A2uiPlayground.Sample;

/// <summary>
/// CopilotKit A2UI Playground agent backed by <see cref="A2uiAguiAgent"/>,
/// <see cref="A2uiChatClient"/>, and <c>A2UI.Hosting.CopilotKit</c>.
/// Configures Playground-specific conventions (<c>Blueprint</c> placeholders,
/// <c>a2ui.pipeline</c> observer, <c>forwardedProps.format</c>, and <c>edited-*</c> hand-edited
/// surface resolution) inside the sample rather than in the shared libraries.
/// </summary>
public sealed class A2uiPlaygroundAgent : A2uiAguiAgent
{
    public A2uiPlaygroundAgent(
        IChatClient chatClient,
        CatalogService catalogService,
        IRoslynCodeLensService codeLensService,
        PlaygroundOptions options,
        PlaygroundSpanTracker spanTracker,
        ActiveRunRegistry runRegistry,
        ILoggerFactory loggerFactory)
        : base(
            chatClient,
            CreateAgentOptions(catalogService, codeLensService, options, spanTracker, loggerFactory),
            runRegistry,
            loggerFactory)
    {
    }

    private static A2uiAguiAgentOptions CreateAgentOptions(
        CatalogService catalogService,
        IRoslynCodeLensService codeLensService,
        PlaygroundOptions options,
        PlaygroundSpanTracker spanTracker,
        ILoggerFactory loggerFactory) => new A2uiAguiAgentOptions
    {
        Name = "default",
        Description = "A2UI Playground .NET Agent",
        Catalog = catalogService.Catalog,
        CatalogResolver = runInput => catalogService.ResolveProfile(ExtractRequestedCatalogId(runInput)).Catalog,
        RendererCapabilitiesResolver = runInput => catalogService.ResolveProfile(ExtractRequestedCatalogId(runInput)).Capabilities,
        FormatResolver = ResolvePlaygroundFormat,
        PendingChildPlaceholderFactory = CreateBlueprintPlaceholder,
        EmitRawTextDeltas = true,
        ConfigureChatOptions = (runContext, chatOptions) =>
        {
            if (string.Equals(runContext.CatalogId, CatalogService.CodeLensCatalogId, StringComparison.Ordinal) &&
                codeLensService.AnalysisTools.Count > 0)
            {
                chatOptions.Tools ??= [];
                foreach (var tool in codeLensService.AnalysisTools)
                {
                    chatOptions.Tools.Add(tool);
                }
            }
        },
        RunObserverFactory = () => new PlaygroundPipelineObserver(
            options.EffectiveModelName,
            catalogService,
            options,
            spanTracker),
        ChatClientOptions = new A2uiChatClientOptions
        {
            Generator = catalogService.Generator,
            DefaultRendererCapabilities = catalogService.RendererCapabilities,
            MacroExpander = null,
            MessagePostProcessor = catalogService.ExpandMacros,
            LoggerFactory = loggerFactory,
            SystemPromptBuilder = ctx => BuildSystemPrompt(ctx, codeLensService),
        },
    }.UseCopilotKit(customSurfaceIdResolver: FindHandEditedSurfaceId);

    private static string? ExtractRequestedCatalogId(RunAgentInput? runInput)
    {
        if (runInput?.ForwardedProperties is { ValueKind: JsonValueKind.Object } root &&
            root.TryGetProperty("catalogId", out var catProp) &&
            catProp.ValueKind == JsonValueKind.String)
        {
            return catProp.GetString();
        }

        return null;
    }

    private static A2uiInferenceFormat ResolvePlaygroundFormat(RunAgentInput? runInput)
    {
        if (runInput?.ForwardedProperties is { ValueKind: JsonValueKind.Object } root &&
            root.TryGetProperty("format", out var formatProp) &&
            formatProp.ValueKind == JsonValueKind.String &&
            A2uiInferenceFormatExtensions.TryParse(formatProp.GetString(), out var parsed))
        {
            return parsed;
        }

        return A2uiInferenceFormat.Express;
    }

    private static JsonObject CreateBlueprintPlaceholder(string pendingId) => new()
    {
        ["id"] = pendingId,
        ["component"] = "Blueprint",
        ["of"] = $"#{pendingId}",
        ["state"] = "pending",
    };

    /// <summary>
    /// Playground convention: when a user hand-edits a surface in the inspector and sends a follow-up,
    /// the frontend seeds an <c>edited-*</c> surface right before the latest user message.
    /// </summary>
    private static string? FindHandEditedSurfaceId(
        RunAgentInput runInput,
        IReadOnlyDictionary<string, AguiPriorSurface> _)
    {
        if (runInput.Messages is { Count: > 0 } messages)
        {
            var seenLatestUser = false;
            for (var i = messages.Count - 1; i >= 0 && i >= messages.Count - 6; i--)
            {
                var m = messages[i];
                if (!seenLatestUser && m is AGUIUserMessage)
                {
                    seenLatestUser = true;
                    continue;
                }

                if (m is AGUIActivityMessage act &&
                    string.Equals(act.ActivityType, CopilotKitSurfaceEnvelope.ActivityType, StringComparison.Ordinal) &&
                    act.Content.ValueKind == JsonValueKind.Object &&
                    act.Content.TryGetProperty("surfaceId", out var sidProp) &&
                    sidProp.ValueKind == JsonValueKind.String)
                {
                    var sid = sidProp.GetString();
                    if (!string.IsNullOrEmpty(sid) && sid.StartsWith("edited-", StringComparison.Ordinal))
                    {
                        return sid;
                    }
                }

                if (m is AGUIToolMessage tool)
                {
                    var parsed = AguiConversationInspector.ParseToolSurfaceResult(
                        AguiConversationInspector.ExtractContentText(tool.Content));
                    if (parsed is not null && parsed.SurfaceId.StartsWith("edited-", StringComparison.Ordinal))
                    {
                        return parsed.SurfaceId;
                    }
                }
            }
        }

        var originalCount = AguiConversationInspector.GetOriginalMessageCount(runInput.ForwardedProperties);
        foreach (var (msgIndex, activityEl) in AguiConversationInspector.EnumerateStashedActivityMessages(runInput.ForwardedProperties).Reverse())
        {
            if (originalCount > 0 && msgIndex < originalCount - 6)
            {
                break;
            }

            if (activityEl.TryGetProperty("activityType", out var actType) &&
                actType.ValueKind == JsonValueKind.String &&
                string.Equals(actType.GetString(), CopilotKitSurfaceEnvelope.ActivityType, StringComparison.Ordinal) &&
                activityEl.TryGetProperty("content", out var contentEl) &&
                contentEl.ValueKind == JsonValueKind.Object &&
                contentEl.TryGetProperty("surfaceId", out var sidProp) &&
                sidProp.ValueKind == JsonValueKind.String)
            {
                var sid = sidProp.GetString();
                if (!string.IsNullOrEmpty(sid) && sid.StartsWith("edited-", StringComparison.Ordinal))
                {
                    return sid;
                }
            }
        }

        return null;
    }

    private static string BuildSystemPrompt(A2uiPromptContext ctx, IRoslynCodeLensService codeLensService)
    {
        var activeCatalogId = ctx.Processor.ActiveCatalogs.FirstOrDefault()?.CatalogId
            ?? CatalogService.PlaygroundCatalogId;

        if (string.Equals(activeCatalogId, CatalogService.CodeLensCatalogId, StringComparison.Ordinal))
        {
            var activeSolution = codeLensService.ActiveSolutionPath ?? "none";
            var mcpStatus = codeLensService.Status.ToString();
            var toolGuidance = $"""
                ROSLYN CODELENS MCP WORKFLOW
                - Active MCP status: {mcpStatus}. Active solution: {activeSolution}.
                - You have read-only Roslyn CodeLens MCP tools attached to this run. Call the relevant analysis tools BEFORE composing your UI so every metric, diagnostic, symbol, dependency edge, and file path comes from real static analysis.
                - Never fabricate symbol names, diagnostic IDs, project names, counts, or file:line references.
                - Tool schema rules: `get_project_dependencies` requires a single `project` parameter; `get_di_registrations` requires a `symbol` parameter (simple or qualified type name).
                - If a tool returns `NoSolutionLoaded` or `SolutionNotTrusted`, render an `McpErrorNotice` macro explaining what to load or trust via the Solution switcher. Never claim you edited files or trusted a workspace automatically.
                """;

            if (ctx.Format == A2uiInferenceFormat.DirectJson)
            {
                return $$"""
                    You are a .NET code intelligence assistant composing A2UI 1.0 surfaces from the Roslyn CodeLens v1 catalog.
                    Reply with exactly one <a2ui-json>...</a2ui-json> block and nothing else.

                    {{toolGuidance}}

                    WRITING ORDER & RULES
                    - Use surfaceId "{{ctx.SurfaceId}}" and catalogId "{{activeCatalogId}}".
                    - Write a JSON array containing a `createSurface` message followed by `updateComponents` (and `updateDataModel` if needed).
                    - Put the "root" component first, then each parent before its children in reading order so the surface paints progressively.
                    - Use ONLY components and macros defined in the catalog below. Never invent component names or use em dashes.

                    {{ctx.PromptSnippet}}
                    """;
            }

            return $"""
                You are a .NET code intelligence assistant composing A2UI surfaces from the Roslyn CodeLens v1 catalog.
                Reply with exactly one <a2ui>...</a2ui> block and nothing else.

                {toolGuidance}

                WRITING ORDER
                - First line: root = ... . Then each parent before its children, in reading order: the surface paints line by line while you write.
                - One component per line, named by what it is (head, health_grid, hotspots). Never nest a component call inside another; reference it by name.
                - Leave out an optional argument you have no value for; never write null. After one you skip, name the rest (caption="...").
                - Use ONLY components and macros defined in the catalog below. Never use em dashes.

                {ctx.PromptSnippet}
                """;
        }

        if (ctx.Format == A2uiInferenceFormat.DirectJson)
        {
            return $$"""
                You compose A2UI 1.0 surfaces for a chat app from the CopilotKit Playground catalog.
                Reply with exactly one <a2ui-json>...</a2ui-json> block and nothing else.

                WRITING ORDER & RULES
                - Use surfaceId "{{ctx.SurfaceId}}" and catalogId "{{activeCatalogId}}".
                - Write a JSON array containing a `createSurface` message followed by `updateComponents` (and `updateDataModel` if needed).
                - Put the "root" component first, then each parent before its children in reading order so the surface paints progressively.
                - Put real values inline as literals. Use {"@path": "/form/x"} only for input values (seed them in dataModel) and inside templates.
                - Use ONLY components defined in the catalog below. Never invent component names or use em dashes.

                {{ctx.PromptSnippet}}
                """;
        }

        return $"""
            You compose A2UI surfaces for a chat app from the CopilotKit Playground catalog.
            Reply with exactly one <a2ui>...</a2ui> block and nothing else.

            WRITING ORDER
            - First line: root = ... . Then each parent before its children, in reading order: the surface paints line by line while you write.
            - One component per line, named by what it is (head, kpis, revenue_chart). Never nest a component call inside another; reference it by name.
            - Put real values inline as literals. Use $/path bindings only for input values (seed them with $/path = value lines at the end) and inside _template rows.
            - Leave out an optional argument you have no value for; never write null. After one you skip, name the rest (caption="...").
            - Use ONLY components defined in the catalog below. Never use em dashes.

            {ctx.PromptSnippet}
            """;
    }
}
