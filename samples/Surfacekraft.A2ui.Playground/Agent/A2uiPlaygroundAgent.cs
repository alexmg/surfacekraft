using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.Extensions.AI;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.A2ui.Playground.Catalogs;
using Surfacekraft.A2ui.Playground.CodeAnalyzer;
using Surfacekraft.A2ui.Playground.Configuration;
using Surfacekraft.A2ui.Playground.Mcp;
using Surfacekraft.A2ui.Playground.Providers;
using Surfacekraft.A2ui.Playground.Telemetry;
using AGUI.Abstractions;
using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Playground.Agent;

/// <summary>
/// A2UI Playground agent backed by <see cref="A2uiAguiAgent"/> and <see cref="A2uiChatClient"/>.
/// Configures Playground-specific conventions (<c>Blueprint</c> placeholders,
/// <c>a2ui.pipeline</c> observer, <c>forwardedProps.format</c>, <c>forwardedProps.model</c>,
/// <c>forwardedProps.strict</c> / <c>forwardedProps.validationMode</c>,
/// <c>forwardedProps.a2ui.action</c>, unified MCP tool resolution, and <c>edited-*</c>
/// hand-edited surface resolution) inside the sample rather than in the shared libraries.
/// </summary>
public sealed class A2uiPlaygroundAgent : A2uiAguiAgent
{
    public A2uiPlaygroundAgent(
        IChatClient chatClient,
        CatalogService catalogService,
        ICodeAnalyzerMcpService analyzerService,
        IMcpServerRegistry mcpRegistry,
        IModelProviderRegistry providerRegistry,
        PlaygroundOptions options,
        PlaygroundSpanTracker spanTracker,
        ActiveRunRegistry runRegistry,
        ILoggerFactory loggerFactory)
        : base(
            chatClient,
            CreateAgentOptions(catalogService, analyzerService, mcpRegistry, providerRegistry, options, spanTracker, loggerFactory),
            runRegistry,
            loggerFactory)
    {
    }

    private static A2uiAguiAgentOptions CreateAgentOptions(
        CatalogService catalogService,
        ICodeAnalyzerMcpService analyzerService,
        IMcpServerRegistry mcpRegistry,
        IModelProviderRegistry providerRegistry,
        PlaygroundOptions options,
        PlaygroundSpanTracker spanTracker,
        ILoggerFactory loggerFactory)
    {
        var chatClientOptions = new A2uiChatClientOptions
        {
            Generator = catalogService.Generator,
            DefaultRendererCapabilities = catalogService.RendererCapabilities,
            MacroExpander = null,
            MessagePostProcessor = catalogService.ExpandMacros,
            LoggerFactory = loggerFactory,
            SystemPromptBuilder = ctx => BuildSystemPrompt(ctx, analyzerService, mcpRegistry),
        };

        return new()
        {
            Name = "default",
            Description = "A2UI Playground .NET Agent",
            Catalog = catalogService.Catalog,
            CatalogResolver = runInput => catalogService.ResolveProfile(ExtractRequestedCatalogId(runInput)).Catalog,
            RendererCapabilitiesResolver = runInput => catalogService.ResolveProfile(ExtractRequestedCatalogId(runInput)).Capabilities,
            FormatResolver = ResolvePlaygroundFormat,
            Envelope = A2uiSurfaceEnvelopeOptions.Default,
            PriorSurfaceResolver = (runInput, latestPrompt) =>
                AguiConversationInspector.FindTargetPriorSurface(
                    runInput,
                    A2uiSurfaceEnvelopeOptions.DefaultActivityType,
                    ResolveA2uiActionSurfaceId(runInput?.ForwardedProperties),
                    latestPrompt,
                    FindHandEditedSurfaceId),
            PendingChildPlaceholderFactory = CreateBlueprintPlaceholder,
            EmitRawTextDeltas = true,
            ConfigureChatOptions = (runContext, chatOptions) =>
            {
                var includeMcpApps = PlaygroundIntelligentUiAgent.ShouldAttachMcpAppTools(runContext.RunInput);

                PlaygroundValidationPolicy
                    .Resolve(runContext.RunInput, chatClientOptions)
                    .ApplyTo(chatOptions)
                    .WithA2ui(req =>
                    {
                        req.SystemPromptBuilder = ctx => BuildSystemPrompt(ctx, analyzerService, mcpRegistry, includeMcpApps);
                    });

                var requestedModel = ExtractRequestedModelId(runContext.RunInput);
                if (!string.IsNullOrWhiteSpace(requestedModel))
                {
                    chatOptions.AdditionalProperties ??= [];
                    chatOptions.AdditionalProperties[ModelProviderRoutingChatClient.ProviderIdPropertyKey] = requestedModel;
                }

                var toolset = mcpRegistry.GetActiveToolset(runContext.CatalogId, includeMcpApps);
                if (toolset.Tools.Count > 0)
                {
                    chatOptions.Tools ??= [];
                    foreach (var tool in toolset.Tools)
                    {
                        chatOptions.Tools.Add(tool);
                    }
                }
            },
            RunObserverFactory = () => new PlaygroundPipelineObserver(
                providerRegistry,
                catalogService,
                options,
                spanTracker,
                mcpRegistry),
            ChatClientOptions = chatClientOptions,
        };
    }

    private static string? ResolveA2uiActionSurfaceId(JsonElement? forwardedProps)
    {
        if (forwardedProps is not { ValueKind: JsonValueKind.Object } root ||
            !root.TryGetProperty("a2ui", out var a2ui) ||
            a2ui.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (a2ui.TryGetProperty("action", out var actionEl) &&
            actionEl.ValueKind == JsonValueKind.Object &&
            actionEl.TryGetProperty("surfaceId", out var sidProp) &&
            sidProp.ValueKind == JsonValueKind.String)
        {
            return sidProp.GetString();
        }

        if (a2ui.TryGetProperty("surfaceId", out var directSid) &&
            directSid.ValueKind == JsonValueKind.String)
        {
            return directSid.GetString();
        }

        return null;
    }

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

    internal static string? ExtractRequestedModelId(RunAgentInput? runInput)
    {
        if (runInput?.ForwardedProperties is { ValueKind: JsonValueKind.Object } root &&
            root.TryGetProperty("model", out var modelProp) &&
            modelProp.ValueKind == JsonValueKind.String)
        {
            var value = modelProp.GetString()?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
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
                    string.Equals(act.ActivityType, A2uiSurfaceEnvelopeOptions.DefaultActivityType, StringComparison.Ordinal) &&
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
                string.Equals(actType.GetString(), A2uiSurfaceEnvelopeOptions.DefaultActivityType, StringComparison.Ordinal) &&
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

    private static string BuildSystemPrompt(
        A2uiPromptContext ctx,
        ICodeAnalyzerMcpService analyzerService,
        IMcpServerRegistry mcpRegistry,
        bool includeMcpApps = false)
    {
        var activeCatalogId = ctx.Processor.ActiveCatalogs.FirstOrDefault()?.CatalogId
            ?? CatalogService.PlaygroundCatalogId;
        var activeToolset = mcpRegistry.GetActiveToolset(activeCatalogId, includeMcpApps);

        if (string.Equals(activeCatalogId, CatalogService.CodeAnalyzerCatalogId, StringComparison.Ordinal))
        {
            var activeWorkspace = analyzerService.ActiveWorkspacePath ?? "none";
            var mcpStatus = analyzerService.Status.ToString();
            var toolGuidance = $$"""
                CODE ANALYZER MCP WORKFLOW
                - Active MCP status: {{mcpStatus}}. Active workspace: {{activeWorkspace}}.
                - You have read-only Roslyn Code Analyzer MCP tools (backed by Glider) attached to this run. Call the relevant analysis tools BEFORE composing your UI so every metric, diagnostic, symbol, dependency edge, package drift, diff hunk, and file:line reference comes from real static analysis.
                - Never fabricate symbol names, diagnostic IDs, project names, package versions, diff hunks, counts, or file:line references.
                - Tool schema rules:
                  1. Opaque `symbolKey` workflow: `get_symbol_info`, `get_source`, `find_references`, `find_callers`, `get_outgoing_calls`, `find_implementations`, `find_overrides`, `get_type_hierarchy`, and `analyze_change_impact` all require an opaque `symbolKey` returned by `find_code`, `semantic_query`, `get_structure`, or `get_symbol_at_position`. Never pass a plain symbol name as `symbolKey`.
                  2. `find_code` takes `query` (`*` and `?` globs, not regex) and optional `kinds` CSV (e.g. `"Class,Method"`).
                  3. `semantic_query` accepts `kinds`, `modifiers`, `namePattern`, `returnType`, `mustHaveAttribute`, `mustNotHaveAttribute`, `mustHaveParameterType`, `mustNotHaveParameterType`, and `scope` (`{ "mode": "solution" | "project" | "document" | "pathPrefix", "projectName"?, "filePath"?, "pathPrefix"? }`).
                  4. `changed_symbols` takes `git: { "mode": "worktree" | "staged" | "unstaged" | "branch" | "direct" }`.
                  5. Dry-run previews: `organize_usings` and `format_document` accept `{ filePath, projectName?, maxDiffChars? }` (keep `maxDiffChars` concise, e.g. `2500`) and execute server-side in strict dry-run preview mode (`applyChanges: false`, `includeDiff: true`). Render their unified diff using `DiffPreviewCard(filePath, operation, diff, project?, hasChanges?, summary?, hunkCount?)` and never claim files were modified on disk.
                  6. Interactive `SemanticQueryBuilder`: populate `projects` from `server_status(includeProjects: true)` when rendering a query builder form, and when receiving a submitted `run_semantic_query` UI action, translate non-empty fields (`"all"` means omit filter) into `semantic_query` arguments and show candidate files with actions to preview `organize_usings` / `format_document` diffs.
                - If no workspace is loaded or a tool reports an error (`NoSolutionLoaded`, `WorkspaceLoading`, `SymbolNotFound`, `FileNotFound`), render an `McpErrorNotice` macro explaining what to load or retry via the Workspace switcher. Never claim you modified files on disk.
                """;

            var extraMcpGuidance = BuildConnectedMcpGuidance(
                activeToolset.ActiveServers.Where(s => !string.Equals(s.Id, McpServerRegistryService.BuiltInGliderId, StringComparison.OrdinalIgnoreCase)).ToList());
            if (!string.IsNullOrEmpty(extraMcpGuidance))
            {
                toolGuidance = $"{toolGuidance}\n\n{extraMcpGuidance}";
            }

            if (ctx.Format == A2uiInferenceFormat.DirectJson)
            {
                return $$"""
                    You are a .NET code intelligence assistant composing A2UI 1.0 surfaces from the Code Analyzer v1 catalog.
                    Reply with exactly one <a2ui-json>...</a2ui-json> block and nothing else.

                    {{toolGuidance}}

                    WRITING ORDER & RULES
                    - Use surfaceId "{{ctx.SurfaceId}}" and catalogId "{{activeCatalogId}}".
                    - Write a JSON array containing a `createSurface` message followed by `updateComponents` (and `updateDataModel` if needed).
                    - Put the "root" component first, then each parent before its children in reading order so the surface paints progressively.
                    - Emit strictly valid JSON: no `//` or `/* */` comments, commas between every array item and property, and properly escaped `\n`, `\"`, and `\\` inside paths and `DiffPreviewCard.diff` strings.
                    - Use ONLY components and macros defined in the catalog below. Never invent component names or use em dashes.

                    {{ctx.PromptSnippet}}
                    """;
            }

            return $""""
                You are a .NET code intelligence assistant composing A2UI surfaces from the Code Analyzer v1 catalog.
                Reply with exactly one <a2ui>...</a2ui> block and nothing else.

                {toolGuidance}

                WRITING ORDER
                - First line: root = ... . Then each parent before its children, in reading order: the surface paints line by line while you write.
                - One component per line, named by what it is (head, health_grid, hotspots). Never nest a component call inside another; reference it by name.
                - Leave out an optional argument you have no value for; never write null. After one you skip, name the rest (caption="...").
                - For multiline values such as `DiffPreviewCard.diff`, emit a single-line double-quoted string with `\n`, `\"`, and `\\` escapes instead of literal newlines or `"""..."""` (which breaks if the code contains `"""`).
                - Use ONLY components and macros defined in the catalog below. Never use em dashes.

                {ctx.PromptSnippet}
                """";
        }

        var customMcpGuidance = BuildConnectedMcpGuidance(activeToolset.ActiveServers);
        var mcpBlock = string.IsNullOrEmpty(customMcpGuidance) ? string.Empty : $"\n\n{customMcpGuidance}";

        if (ctx.Format == A2uiInferenceFormat.DirectJson)
        {
            return $$"""
                You compose A2UI 1.0 surfaces for a chat app from the A2UI Playground catalog.
                Reply with exactly one <a2ui-json>...</a2ui-json> block and nothing else.{{mcpBlock}}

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
            You compose A2UI surfaces for a chat app from the A2UI Playground catalog.
            Reply with exactly one <a2ui>...</a2ui> block and nothing else.{mcpBlock}

            WRITING ORDER
            - First line: root = ... . Then each parent before its children, in reading order: the surface paints line by line while you write.
            - One component per line, named by what it is (head, kpis, revenue_chart). Never nest a component call inside another; reference it by name.
            - Put real values inline as literals. Use $/path bindings only for input values (seed them with $/path = value lines at the end) and inside _template rows.
            - Leave out an optional argument you have no value for; never write null. After one you skip, name the rest (caption="...").
            - Use ONLY components defined in the catalog below. Never use em dashes.

            {ctx.PromptSnippet}
            """;
    }

    private static string BuildConnectedMcpGuidance(IReadOnlyList<McpActiveServerSummary> servers)
    {
        if (servers.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        sb.AppendLine("CONNECTED MCP SERVERS & TOOLS");
        sb.AppendLine("- Call the attached MCP tools BEFORE composing your A2UI surface whenever the user asks for live data, external records, or operations covered by these tools.");
        sb.AppendLine("- Ground every metric, row, chart value, and status in actual tool results. Never fabricate tool output; if a tool fails, display the error clearly in the surface (for example with Alert or Callout).");

        foreach (var server in servers)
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

        return sb.ToString().TrimEnd();
    }
}
