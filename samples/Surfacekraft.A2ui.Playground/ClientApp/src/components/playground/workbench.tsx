"use client";

import {
  useCallback,
  useEffect,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
} from "react";
import { AlertTriangle, Check, Copy, Cpu, PanelRightOpen, SquarePen } from "lucide-react";
import { AgentTap } from "@/components/app/agent-tap";
import { useMode } from "@/components/app/providers";
import { copyText } from "@/lib/copy-text";
import { modelLabel } from "@/lib/model-options";
import { fetchMcpRegistry } from "@/lib/mcp-api";
import type { McpRegistrySnapshot } from "@/lib/mcp-api";
import { fetchProviderRegistry } from "@/lib/provider-api";
import type { ModelProviderRegistrySnapshot } from "@/lib/provider-api";
import { runStore, useRunStore } from "@/lib/run-store";
import { cn } from "@/lib/utils";
import { CatalogDrawer } from "./catalog-drawer";
import { CatalogSwitcher } from "./catalog-switcher";
import { Composer, focusRing } from "./composer";
import {
  clearStoredJsonDraft,
  editorMemory,
  hasStoredJsonDraft,
} from "./json-editor";
import { LinkContext, useLinkState, useShownLines } from "./lines";
import type { LineViewMode } from "./lines";
import { McpDrawer } from "./mcp-drawer";
import { McpTrigger } from "./mcp-trigger";
import { ProtocolSwitcher } from "./protocol-switcher";
import { ProviderDrawer } from "./provider-drawer";
import { WorkspaceSwitcher } from "./workspace-switcher";
import { LinesBeside, Thread, useAgentPulse } from "./thread";
import type { OnSelect, Selection } from "./thread";
import { isHandEdited, runOf, surfaceOfTurn, useTurns } from "./turns";
import { WritesPane } from "./writes-pane";
import type { WritesTab } from "./writes-pane";
import "./compact.css";

let heroRisePlayed = false;

function CodeAnalyzerDisabledBanner({
  envDisabled,
  compact = false,
  onOpenMcp,
}: {
  envDisabled: boolean;
  compact?: boolean;
  onOpenMcp: () => void;
}) {
  const [copied, setCopied] = useState(false);
  const copyFlag = () => {
    void copyText("CODE_ANALYZER_ENABLED=true").then((ok) => {
      if (!ok) return;
      setCopied(true);
      setTimeout(() => setCopied(false), 1500);
    });
  };
  return (
    <div
      role="status"
      data-code-analyzer-disabled-banner
      className={cn(
        "flex flex-wrap items-center justify-between gap-x-3 gap-y-2 border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] text-left leading-snug text-foreground",
        compact
          ? "border-x-0 border-t-0 px-4 py-2 text-[12px]"
          : "wb-rise mx-auto mt-3 w-full max-w-[640px] rounded-[8px] px-3.5 py-2.5 text-[12.5px]",
      )}
      style={compact ? undefined : ({ "--rise": 3 } as React.CSSProperties)}
    >
      <div className="flex min-w-[240px] flex-1 items-start gap-2">
        <AlertTriangle
          className="mt-0.5 size-3.5 flex-none text-[var(--wb-amber)]"
          aria-hidden
        />
        <span className="min-w-0 flex-1 text-[var(--pg-dim)]">
          <strong className="font-medium text-foreground">
            Glider Roslyn MCP is disabled.
          </strong>{" "}
          {envDisabled
            ? "Restart the host with CODE_ANALYZER_ENABLED=true to run live .NET workspace queries."
            : "Enable Glider in MCP servers to run live .NET workspace queries."}
        </span>
      </div>
      {envDisabled ? (
        <button
          type="button"
          onClick={copyFlag}
          data-copy-code-analyzer-flag
          className={cn(
            "inline-flex flex-none items-center gap-1.5 rounded-[6px] border border-[var(--wb-amber-line)] bg-[var(--pg-panel)] px-2.5 py-1 font-mono text-[11.5px] font-medium text-foreground transition-colors hover:bg-[var(--pg-raised)]",
            focusRing,
          )}
        >
          {copied ? (
            <Check className="size-3 text-[var(--pg-fixed)]" aria-hidden />
          ) : (
            <Copy className="size-3 text-[var(--pg-dim)]" aria-hidden />
          )}
          <span>{copied ? "Copied" : "CODE_ANALYZER_ENABLED=true"}</span>
        </button>
      ) : (
        <button
          type="button"
          onClick={onOpenMcp}
          className={cn(
            "flex-none rounded-[6px] border border-[var(--wb-amber-line)] bg-[var(--pg-panel)] px-2.5 py-1 text-[12px] font-medium text-foreground transition-colors hover:bg-[var(--pg-raised)]",
            focusRing,
          )}
        >
          MCP servers
        </button>
      )}
    </div>
  );
}
/** The visitor's choice of side panel, kept for the next visit. */
const PANE_KEY = "a2ui-writes-pane";
type Pane = "open" | "collapsed";

/**
 * The front door: the conversation first, each generated UI inline under the prompt that asked for it,
 * and beside it the lines the model wrote for the selected surface, linked both ways. The side panel
 * collapses to a 44px rail from 768px upward, while each surface includes an in-stage responsive
 * viewport frame (`375px` | `768px` | `Full` + drag resize).
 */
export function Workbench() {
  const turns = useTurns();
  const { rail: activeRail, model, setModel, models, refreshModels, catalogId } = useMode();
  // Agent events for the surfaces, heard from before the first run: the thread mounts only once one starts.
  useAgentPulse();

  // The selected turn and (for multi-artifact turns) specific artifact key: newest unless clicked.
  const [picked, setPicked] = useState<{
    turnId: string;
    artifactKey?: string;
  } | null>(null);
  const lastId = turns[turns.length - 1]?.id;
  useEffect(() => setPicked(null), [lastId]);
  const turn =
    (picked ? turns.find((t) => t.id === picked.turnId) : undefined) ??
    turns[turns.length - 1];
  const run = useRunStore((s) => runOf(turn, s.runs));
  const surfaceKey =
    (picked?.artifactKey &&
    turn &&
    (turn.artifacts.some((a) => a.key === picked.artifactKey) ||
      turn.updatedKey === picked.artifactKey)
      ? picked.artifactKey
      : null) ?? surfaceOfTurn(turn, run);
  const surfaceOps =
    useRunStore((s) =>
      surfaceKey ? s.surfaces[surfaceKey]?.ops : undefined,
    ) ?? null;

  const [lineView, setLineView] = useState<LineViewMode>("authored");
  const [catalogOpen, setCatalogOpen] = useState(false);
  const [mcpOpen, setMcpOpen] = useState(false);
  const [mcpRegistry, setMcpRegistry] = useState<McpRegistrySnapshot | null>(
    null,
  );
  const [providersOpen, setProvidersOpen] = useState(false);
  const [providerRegistry, setProviderRegistry] =
    useState<ModelProviderRegistrySnapshot | null>(null);

  const refreshMcp = useCallback(async () => {
    try {
      const data = await fetchMcpRegistry();
      setMcpRegistry(data);
    } catch {
      // Non-fatal: MCP endpoints may not be reachable in static preview mode.
    }
  }, []);

  const refreshProviders = useCallback(async () => {
    try {
      const data = await fetchProviderRegistry();
      setProviderRegistry(data);
    } catch {
      // Non-fatal in static preview mode.
    }
    await refreshModels();
  }, [refreshModels]);

  useEffect(() => {
    void refreshMcp();
  }, [refreshMcp]);

  useEffect(() => {
    if (mcpOpen) void refreshMcp();
  }, [mcpOpen, refreshMcp]);

  useEffect(() => {
    if (providersOpen) void refreshProviders();
  }, [providersOpen, refreshProviders]);

  const anyMcpConnecting =
    mcpRegistry?.servers.some((s) => s.enabled && s.status === "connecting") ??
    false;
  useEffect(() => {
    if (!anyMcpConnecting) return;
    const timer = window.setTimeout(() => void refreshMcp(), 2500);
    return () => window.clearTimeout(timer);
  }, [anyMcpConnecting, mcpRegistry, refreshMcp]);

  const shown = useShownLines({
    run,
    ops: surfaceOps,
    handEdited: !!turn && isHandEdited(turn),
    lineView,
  });

  // The JSON tab shows the selected surface.
  useEffect(() => {
    if (surfaceKey) runStore.select(surfaceKey);
  }, [surfaceKey]);

  // The line <-> component link and macro toggle start over with each surface.
  const link = useLinkState();
  const { setHover, togglePin, pinned } = link;
  const linkScope = surfaceKey ?? turn?.id ?? "";
  useEffect(() => {
    setHover(null);
    setLineView("authored");
    if (pinned) togglePin(pinned);
    // Only when the surface on screen changes.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [linkScope]);

  const selection = useMemo<Selection>(
    () => ({
      key: surfaceKey,
      count: shown.lines.filter((l) => l.kind === "line").length,
      format: shown.format,
      lineOf: shown.lineOf,
      ops: surfaceOps,
    }),
    [surfaceKey, shown, surfaceOps],
  );

  const [tab, setTab] = useState<WritesTab>("lines");

  // 768px and up: the side panel, open or collapsed to a rail. Unknown (null) until the stored choice is
  // read, before the first paint.
  const [pane, setPane] = useState<Pane | null>(null);
  useLayoutEffect(() => {
    let stored: string | null = null;
    try {
      stored = localStorage.getItem(PANE_KEY);
    } catch {
      // Storage blocked: the panel starts open.
    }
    setPane(stored === "collapsed" ? "collapsed" : "open");
  }, []);
  const collapsed = pane === "collapsed";
  const setCollapsed = useCallback((next: boolean) => {
    setPane(next ? "collapsed" : "open");
    try {
      localStorage.setItem(PANE_KEY, next ? "collapsed" : "open");
    } catch {
      // Storage blocked (a private window, a sandboxed frame): the choice lasts until the page reloads.
    }
  }, []);
  // Focus follows the control: collapsing lands on the rail that brings the panel back, and the rail lands
  // on the panel's collapse button.
  const rail = useRef<HTMLButtonElement>(null);
  const collapseBtn = useRef<HTMLButtonElement>(null);
  const collapse = () => {
    setCollapsed(true);
    requestAnimationFrame(() => rail.current?.focus());
  };
  const expand = () => {
    setCollapsed(false);
    requestAnimationFrame(() => collapseBtn.current?.focus());
  };

  const onSelect = useCallback<OnSelect>(
    (turnId, open, artifactKey) => {
      setPicked({ turnId, artifactKey });
      if (open) setCollapsed(false);
    },
    [setCollapsed],
  );

  // Editing by hand: the JSON tab's editor, a mode of the panel's own. It opens wide (unless the visitor
  // narrowed it this visit), and Done goes back to the tab it came from.
  const [jsonKey, setJsonKey] = useState(0);
  const [jsonWide, setJsonWide] = useState(false);
  const [editing, setEditingState] = useState(() => editorMemory.editing);
  const [storedDraft, setStoredDraft] = useState(false);
  const hand = tab === "json" && editing;
  useEffect(() => {
    setStoredDraft(hasStoredJsonDraft(catalogId));
  }, [catalogId, editing, tab]);
  const hasJsonDraft = storedDraft;
  const handFrom = useRef<WritesTab>("lines");
  const keptNarrow = useRef(false);
  const setEditing = (on: boolean) => {
    if (on && !hand) handFrom.current = tab;
    editorMemory.editing = on;
    setEditingState(on);
    setJsonWide(on && !keptNarrow.current);
  };
  const onJsonWide = (next: boolean) => {
    keptNarrow.current = !next;
    setJsonWide(next);
  };
  const doneEditing = () => {
    const to = handFrom.current;
    setEditing(false);
    setTab(to);
    if (!turns.length) {
      requestAnimationFrame(() =>
        document.getElementById("wb-prompt")?.focus(),
      );
      return;
    }
    requestAnimationFrame(() =>
      document.getElementById(`wb-tab-${to}`)?.focus(),
    );
  };

  // "Start without AI": straight into the editor (a starter, no model).
  const startWithoutAI = () => {
    editorMemory.focus = true;
    const resuming = hand;
    setEditing(true);
    setTab("json");
    if (!resuming) setJsonKey((k) => k + 1);
    setCollapsed(false);
  };

  // A prompt went out: its answer is the selected surface, in the conversation.
  // The first prompt of an empty chat also opens the side panel so the A2UI can be watched streaming in.
  // It does not overwrite the stored choice, and a restored chat leaves the panel as it was.
  const emptyChat = useRef(!turns.length);
  emptyChat.current = !turns.length;
  const onSent = useCallback(() => {
    setPicked(null);
    if (emptyChat.current) setPane("open");
  }, []);

  const newChatRef = useRef<(() => void) | null>(null);
  const handleNewChat = () => {
    setPicked(null);
    setEditing(false);
    setTab("lines");
    clearStoredJsonDraft(catalogId);
    setStoredDraft(false);
    newChatRef.current?.();
  };

  // The JSON editor's "Ask the model to change this" sends the request: show the conversation it lands in.
  useEffect(() => {
    const show = () => onSent();
    window.addEventListener("a2ui:show-chat", show);
    return () => window.removeEventListener("a2ui:show-chat", show);
  }, [onSent]);

  const mainRef = useRef<HTMLElement>(null);
  const [portal, setPortal] = useState<HTMLElement | null>(null);
  useEffect(() => {
    setPortal(mainRef.current?.closest<HTMLElement>(".pg-root") ?? null);
  }, []);

  const writer = modelLabel(run?.model ?? model, models) || "Model";
  // Present tense while the lines stream in, past tense once the run is over.
  const writing = !run || run.status === "running";
  // A template drew the surface (its lines are decompiled), so no model wrote them; by hand, nobody did.
  const title = hand
    ? "Editing by hand"
    : run?.path === "fixed"
      ? "From a template"
      : `${writer} ${writing ? "writes" : "wrote"}`;
  // The tab is named for what it shows: an Express run that fell back to JSON ends in JSON lines.
  const linesLabel = shown.format === "json" ? "JSON stream" : "Express";
  const [animateHeroRise] = useState(() => !heroRisePlayed);
  useEffect(() => {
    heroRisePlayed = true;
  }, []);
  const heroRise = animateHeroRise ? "wb-rise" : undefined;

  const wide = jsonWide && hand;
  const soloHand = hand && !turns.length;
  const lineCount = hand ? 0 : selection.count;
  const gliderServer = mcpRegistry?.servers.find((s) => s.id === "glider");
  const gliderEnvDisabled =
    gliderServer?.status === "disabled" &&
    Boolean(gliderServer.statusMessage?.includes("CODE_ANALYZER_ENABLED"));
  const gliderDisabled =
    gliderServer?.status === "disabled" || gliderServer?.enabled === false;
  const codeAnalyzerBlocked =
    activeRail === "a2ui" && catalogId === "code-analyzer" && gliderDisabled;
  const composerDisabledReason = codeAnalyzerBlocked
    ? gliderEnvDisabled
      ? "Glider Roslyn MCP is disabled — restart with CODE_ANALYZER_ENABLED=true."
      : "Enable Glider Roslyn MCP in MCP servers to run Code Analyzer queries."
    : null;
  // An empty chat is a landing: the heading, starter prompts and the prompt box, centered on their own. The
  // conversation and the side panel take over with the first prompt (or full-bleed "start without AI").
  const landing = !turns.length && !hand;

  return (
    <LinkContext.Provider value={link}>
      <LinesBeside.Provider value={!collapsed}>
        <AgentTap />
        <main
          ref={mainRef}
          id="main"
          data-pane={pane ?? undefined}
          data-landing={landing || undefined}
          data-solo-hand={soloHand || undefined}
          className={cn(
            "wb wb-main relative grid min-h-0 flex-1 grid-cols-1 overflow-hidden",
            // Wide, the editor and its preview sit side by side from about 1280px.
            wide
              ? "min-[768px]:grid-cols-[minmax(0,1fr)_minmax(0,1.4fr)] min-[1100px]:grid-cols-[minmax(0,1fr)_minmax(0,2fr)]"
              : "min-[768px]:grid-cols-[minmax(0,1fr)_340px] min-[1024px]:grid-cols-[minmax(0,1fr)_380px] min-[1280px]:grid-cols-[minmax(0,1fr)_460px]",
          )}
        >
          <section
            aria-label="Conversation"
            inert={soloHand || undefined}
            aria-hidden={soloHand || undefined}
            className={cn(
              "flex min-h-0 min-w-0 flex-col",
              soloHand && "hidden",
              !landing &&
                !soloHand &&
                "min-[768px]:border-r min-[768px]:border-[var(--pg-line)]",
            )}
          >
            {/* One Composer for the landing and the chat: it only changes layout, so the first send (and New
                chat) keeps the prompt focused instead of swapping in another textarea. */}
            <div
              className={cn(
                "flex min-h-0 flex-1 flex-col",
                landing && "wb-scroll overflow-y-auto",
              )}
            >
              <div
                className={
                  landing
                    ? "my-auto py-10"
                    : "flex min-h-0 flex-1 flex-col"
                }
                data-wb-landing={landing || undefined}
              >
                {landing ? (
                  <header className="mx-auto max-w-[680px] px-6 text-center">
                    <div className={cn(heroRise, "mb-4 flex justify-center")}>
                      <ProtocolSwitcher size="landing" />
                    </div>
                    <h1
                      style={
                        animateHeroRise
                          ? ({ "--rise": 1 } as React.CSSProperties)
                          : undefined
                      }
                      className={cn(
                        heroRise,
                        "font-display text-balance text-[32px] font-bold leading-[1.08] tracking-[-0.025em]",
                      )}
                    >
                      {activeRail === "mcp-apps" ? (
                        <>Run isolated&nbsp;MCP&nbsp;Apps.</>
                      ) : activeRail === "intelligent-ui" ? (
                        <>Generate interactive&nbsp;sandboxes.</>
                      ) : activeRail === "auto" ? (
                        <>Route to the right&nbsp;protocol.</>
                      ) : catalogId === "code-analyzer" ? (
                        <>Inspect .NET&nbsp;with&nbsp;A2UI.</>
                      ) : (
                        <>Watch an&nbsp;agent write&nbsp;UI.</>
                      )}
                    </h1>
                    <p
                      style={
                        animateHeroRise
                          ? ({ "--rise": 2 } as React.CSSProperties)
                          : undefined
                      }
                      className={cn(
                        heroRise,
                        "mx-auto mt-3 max-w-[50ch] text-balance text-[15px] leading-[1.55] text-[var(--pg-dim)]",
                      )}
                    >
                      {activeRail === "mcp-apps" ? (
                        <>
                          Launch pre-built <code className="font-mono text-[13.5px] text-foreground/85">ui://</code> iframe apps from connected MCP servers over mediated JSON-RPC—isolated from A2UI.
                        </>
                      ) : activeRail === "intelligent-ui" ? (
                        <>
                          Stream bespoke HTML, SVG, CSS, and JavaScript widgets inside an isolated sandbox iframe.
                        </>
                      ) : activeRail === "auto" ? (
                        <>
                          Let the presentation router choose Text, A2UI, Intelligent UI, or connected MCP Apps for each prompt.
                        </>
                      ) : catalogId === "code-analyzer" ? (
                        <>
                          Ask about codebase health, diagnostic matrices,
                          package drift, semantic queries, or dry-run diff
                          previews via Glider Roslyn MCP.
                        </>
                      ) : (
                        <>
                          Stream schema-validated A2UI surfaces and switch design systems live with zero backend changes.
                        </>
                      )}
                    </p>
                    {activeRail !== "intelligent-ui" ? (
                      <div
                        data-wb-solution-wrap
                        style={
                          animateHeroRise
                            ? ({ "--rise": 3 } as React.CSSProperties)
                            : undefined
                        }
                        className={cn(
                          heroRise,
                          "mt-3.5 flex flex-wrap items-center justify-center gap-2",
                        )}
                      >
                        {activeRail === "a2ui" ? (
                          <CatalogSwitcher size="compact" />
                        ) : null}
                        {activeRail === "a2ui" &&
                        catalogId === "code-analyzer" &&
                        !codeAnalyzerBlocked ? (
                          <WorkspaceSwitcher portal={portal} variant="landing" />
                        ) : null}
                        <McpTrigger
                          registry={mcpRegistry}
                          catalogId={catalogId}
                          rail={activeRail}
                          variant="landing"
                          onClick={() => setMcpOpen(true)}
                        />
                      </div>
                    ) : null}
                    {codeAnalyzerBlocked ? (
                      <CodeAnalyzerDisabledBanner
                        envDisabled={gliderEnvDisabled}
                        onOpenMcp={() => setMcpOpen(true)}
                      />
                    ) : null}
                  </header>
                ) : (
                  <>
                    {!soloHand ? (
                      <h1 className="sr-only">
                        Surfacekraft Playground workbench
                      </h1>
                    ) : null}
                    <div
                      data-wb-conv-head
                      className="@container flex h-[52px] min-w-0 flex-none items-center justify-between gap-2 border-b border-[var(--pg-line)] bg-[var(--pg-bg)] px-5 @max-[439px]:px-3.5"
                    >
                      <ProtocolSwitcher size="compact" portal={portal} />
                      <div className="flex flex-none items-center gap-1.5">
                        {activeRail === "a2ui" && catalogId === "code-analyzer" ? (
                          <WorkspaceSwitcher portal={portal} variant="header" />
                        ) : null}
                        <McpTrigger
                          registry={mcpRegistry}
                          catalogId={catalogId}
                          rail={activeRail}
                          variant="header"
                          onClick={() => setMcpOpen(true)}
                        />
                        <button
                          type="button"
                          onClick={() => setProvidersOpen(true)}
                          data-providers-trigger
                          aria-label="Model providers"
                          title="Configure model providers"
                          className={cn(
                            "inline-flex size-8 flex-none items-center justify-center rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line-strong)] hover:bg-[var(--pg-raised)] hover:text-foreground",
                            focusRing,
                          )}
                        >
                          <Cpu className="size-3.5" aria-hidden />
                        </button>
                        <button
                          type="button"
                          onClick={handleNewChat}
                          data-new-chat
                          aria-label="New chat"
                          title="Start a new chat"
                          className={cn(
                            "inline-flex h-8 flex-none items-center justify-center gap-1.5 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-2.5 text-[12.5px] font-medium text-foreground transition-colors hover:border-[var(--pg-line-strong)] hover:bg-[var(--pg-raised)] @max-[499px]:size-8 @max-[499px]:px-0",
                            focusRing,
                          )}
                        >
                          <SquarePen
                            className="size-3.5 flex-none text-[var(--pg-dim)]"
                            aria-hidden
                          />
                          <span className="hidden @[500px]:inline">New chat</span>
                        </button>
                      </div>
                    </div>
                    {codeAnalyzerBlocked ? (
                      <CodeAnalyzerDisabledBanner
                        envDisabled={gliderEnvDisabled}
                        compact
                        onOpenMcp={() => setMcpOpen(true)}
                      />
                    ) : null}
                    <Thread
                      turns={turns}
                      selection={selection}
                      onSelect={onSelect}
                    />
                  </>
                )}
                <Composer
                  landing={landing}
                  empty={!turns.length}
                  noAILine={!hand}
                  hasJsonDraft={hasJsonDraft}
                  disabledReason={composerDisabledReason}
                  mcpRegistry={mcpRegistry}
                  onSent={onSent}
                  onStartWithoutAI={startWithoutAI}
                  onOpenCatalog={() => setCatalogOpen(true)}
                  onOpenProviders={() => setProvidersOpen(true)}
                  newChatRef={newChatRef}
                />
              </div>
            </div>
          </section>

          {landing ? null : (
            <>
              <WritesPane
                title={title}
                linesLabel={linesLabel}
                shown={shown}
                lineView={lineView}
                onLineView={setLineView}
                tab={tab}
                onTab={setTab}
                runId={run ? run.id : turn ? null : undefined}
                jsonKey={jsonKey}
                jsonWide={jsonWide}
                onJsonWide={onJsonWide}
                editing={editing}
                soloHand={soloHand}
                portal={portal}
                onEditing={setEditing}
                onDone={doneEditing}
                onCollapse={collapse}
                onOpenCatalog={() => setCatalogOpen(true)}
                collapseRef={collapseBtn}
                className="bg-[var(--pg-bg)]"
              />

              {/* The collapsed panel: a rail at the window's edge, the whole of it a button that opens it again. */}
              <button
                ref={rail}
                type="button"
                onClick={expand}
                aria-expanded={false}
                aria-controls="wb-writes-pane"
                title="Expand panel"
                data-wb-rail
                // The ring sits inside the rail: outside it, the window's edge would cut it off.
                className={cn(
                  focusRing,
                  "wb-rail group min-h-0 flex-col items-center gap-3 bg-[var(--pg-bg)] pt-2.5 text-[var(--pg-dim)] transition-colors hover:bg-[var(--pg-surface)] hover:text-foreground focus-visible:-outline-offset-2",
                )}
              >
                <span className="flex size-8 flex-none items-center justify-center rounded-[6px] transition-colors group-hover:bg-[var(--pg-raised)]">
                  <PanelRightOpen className="size-4" aria-hidden />
                </span>
                <span className="wb-rail-label text-[13px] font-medium">
                  <span className="sr-only">Expand panel: </span>
                  {title}
                  {lineCount ? (
                    <span className="font-mono text-[12px] font-normal">
                      {` · ${lineCount} ${lineCount === 1 ? "line" : "lines"}`}
                    </span>
                  ) : null}
                </span>
              </button>
            </>
          )}
        </main>
        <CatalogDrawer open={catalogOpen} onOpenChange={setCatalogOpen} />
        <McpDrawer
          open={mcpOpen}
          onOpenChange={setMcpOpen}
          registry={mcpRegistry}
          onRegistryChange={setMcpRegistry}
          onRefreshRegistry={refreshMcp}
        />
        <ProviderDrawer
          open={providersOpen}
          onOpenChange={setProvidersOpen}
          registry={providerRegistry}
          activeModelId={model}
          onSelectModel={setModel}
          onRegistryChange={(next) => {
            setProviderRegistry(next);
            void refreshModels();
          }}
          onRefreshRegistry={refreshProviders}
        />
      </LinesBeside.Provider>
    </LinkContext.Provider>
  );
}
