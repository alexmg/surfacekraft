"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import type { SubmitEvent } from "react";
import { Popover } from "radix-ui";
import {
  Activity,
  ChevronDown,
  FolderGit2,
  Loader2,
  Plus,
  RefreshCw,
  RotateCw,
  Trash2,
} from "lucide-react";
import { CODE_ANALYZER_CATALOG_ID } from "@/a2ui/code-analyzer/ids";
import { StaticSurface } from "@/components/app/static-surface";
import type { A2UIOp } from "@/lib/run-store";
import { cn } from "@/lib/utils";

type WorkspaceInfo = {
  name: string;
  path: string;
  solutionRoot?: string | null;
  projectCount?: number | null;
  projects?: string[] | null;
  sdkStyleCount?: number;
  legacyCount?: number;
};

type WorkspaceStatePayload = {
  status: "disabled" | "starting" | "ready" | "unavailable";
  statusMessage?: string | null;
  defaultSolutionPath?: string | null;
  activeWorkspace?: WorkspaceInfo | null;
  fileWatcherEnabled?: boolean;
  fileWatcherState?: string | null;
  providerName?: string | null;
};

type WorkspaceSseEvent =
  | {
      type: "a2ui";
      surfaceId: string;
      status?: "streaming" | "ready";
      op: A2UIOp;
    }
  | {
      type: "result";
      ok: boolean;
      error?: string | null;
      state?: WorkspaceStatePayload;
    };

function basenameOf(filePath?: string | null): string {
  if (!filePath) return "";
  const parts = filePath.split(/[\\/]/).filter(Boolean);
  return parts[parts.length - 1] ?? filePath;
}

const focusRing =
  "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--wb-violet-ring)]";

const landingTrigger =
  "inline-flex h-8 max-w-full items-center gap-2 rounded-[6px] border border-[var(--pg-line-strong)] bg-[var(--pg-panel)] px-3 text-[12.5px] font-medium text-foreground shadow-[0_6px_20px_-14px_var(--pg-shadow)] transition-[border-color,background-color] hover:border-[var(--wb-violet-line)]";

const headerTrigger =
  "inline-flex h-8 min-w-8 shrink overflow-hidden max-w-[14rem] items-center gap-1.5 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-panel)] px-2.5 text-[12.5px] font-medium text-foreground transition-[border-color,background-color] hover:border-[var(--pg-line-strong)] @max-[559px]:size-8 @max-[559px]:flex-none @max-[559px]:justify-center @max-[559px]:px-0";

/**
 * Workspace switcher pill & popover for the Code Analyzer catalog.
 * Displays the active `.sln`/`.slnx`/`.csproj` workspace and file-watcher status,
 * supports Reload / Unload, and loads another local workspace with live
 * SSE-streamed A2UI `OperationProgress` ops inside `StaticSurface`.
 */
export function WorkspaceSwitcher({
  portal,
  variant = "header",
}: {
  portal: HTMLElement | null;
  variant?: "landing" | "header";
}) {
  const [open, setOpen] = useState(false);
  const [state, setState] = useState<WorkspaceStatePayload | null>(null);
  const [fetching, setFetching] = useState(false);
  const [busyAction, setBusyAction] = useState<"reload" | "unload" | null>(
    null,
  );
  const [error, setError] = useState<string | null>(null);

  const [pathInput, setPathInput] = useState("");
  const [streamingOp, setStreamingOp] = useState(false);
  const [loadOps, setLoadOps] = useState<A2UIOp[]>([]);
  const [loadStatus, setLoadStatus] = useState<"streaming" | "ready">("ready");
  const abortRef = useRef<AbortController | null>(null);

  const refresh = useCallback(async () => {
    setFetching(true);
    try {
      const res = await fetch("/api/code-analyzer/workspace", {
        cache: "no-store",
      });
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
      const data = (await res.json()) as WorkspaceStatePayload;
      setState(data);
      setError(null);
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "Failed to query workspace status.",
      );
    } finally {
      setFetching(false);
    }
  }, []);

  useEffect(() => {
    void refresh();
  }, [refresh]);

  useEffect(() => {
    if (open) void refresh();
  }, [open, refresh]);

  useEffect(() => {
    return () => {
      abortRef.current?.abort();
    };
  }, []);

  const active = state?.activeWorkspace ?? null;
  const isDisabled = state?.status === "disabled";

  const pillLabel = active
    ? basenameOf(active.path) || active.name
    : state?.status === "starting"
      ? "Starting MCP..."
      : state?.status === "disabled"
        ? "MCP disabled"
        : state?.status === "unavailable"
          ? "MCP offline"
          : state?.defaultSolutionPath
            ? basenameOf(state.defaultSolutionPath)
            : "Workspace";

  const streamWorkspaceOperation = async (
    url: string,
    payload: Record<string, unknown>,
    onSuccess?: () => void,
  ) => {
    abortRef.current?.abort();
    const ctl = new AbortController();
    abortRef.current = ctl;

    setStreamingOp(true);
    setError(null);
    setLoadOps([]);
    setLoadStatus("streaming");

    try {
      const res = await fetch(url, {
        method: "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify(payload),
        signal: ctl.signal,
      });

      if (!res.ok) {
        const body = (await res.json().catch(() => ({}))) as {
          error?: string;
        };
        throw new Error(body.error ?? `HTTP ${res.status}`);
      }

      if (!res.body) {
        throw new Error("Server returned an empty stream.");
      }

      const reader = res.body.getReader();
      const decoder = new TextDecoder();
      let buffer = "";

      while (true) {
        const { value, done } = await reader.read();
        if (done) break;
        buffer += decoder.decode(value, { stream: true });

        let boundary: number;
        while ((boundary = buffer.indexOf("\n\n")) !== -1) {
          const chunk = buffer.slice(0, boundary);
          buffer = buffer.slice(boundary + 2);

          for (const line of chunk.split("\n")) {
            if (!line.startsWith("data:")) continue;
            const raw = line.slice(5).trim();
            if (!raw) continue;
            try {
              const ev = JSON.parse(raw) as WorkspaceSseEvent;
              if (ev.type === "a2ui" && ev.op) {
                setLoadOps((prev) => [...prev, ev.op]);
                setLoadStatus(ev.status === "ready" ? "ready" : "streaming");
              } else if (ev.type === "result") {
                if (ev.state) setState(ev.state);
                setLoadStatus("ready");
                if (!ev.ok && ev.error) {
                  setError(ev.error);
                } else if (ev.ok) {
                  onSuccess?.();
                }
              }
            } catch {
              // Ignore malformed partial JSON frame.
            }
          }
        }
      }
    } catch (err) {
      if ((err as Error).name !== "AbortError") {
        setError(
          err instanceof Error ? err.message : "Workspace operation failed.",
        );
      }
      setLoadStatus("ready");
    } finally {
      setStreamingOp(false);
    }
  };

  const handleLoadSubmit = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    const trimmed = pathInput.trim();
    if (!trimmed || streamingOp || busyAction) return;

    await streamWorkspaceOperation(
      "/api/code-analyzer/workspace/load",
      { path: trimmed, includeProjects: true },
      () => setPathInput(""),
    );
  };

  const handleReload = async () => {
    if (streamingOp || busyAction) return;
    setBusyAction("reload");
    try {
      await streamWorkspaceOperation(
        "/api/code-analyzer/workspace/reload",
        { includeProjects: true },
      );
    } finally {
      setBusyAction(null);
    }
  };

  const handleUnload = async () => {
    if (streamingOp || busyAction) return;
    setBusyAction("unload");
    setError(null);
    try {
      const res = await fetch("/api/code-analyzer/workspace/unload", {
        method: "POST",
      });
      const body = (await res.json()) as {
        ok?: boolean;
        error?: string;
        state?: WorkspaceStatePayload;
      };
      if (body.state) setState(body.state);
      if (!res.ok || body.ok === false) {
        setError(body.error ?? "Failed to unload workspace.");
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : "Unload request failed.");
    } finally {
      setBusyAction(null);
    }
  };

  const watcherLabel = state?.fileWatcherEnabled
    ? `Watcher: ${state.fileWatcherState ?? "active"}`
    : "Watcher: off";

  return (
    <Popover.Root open={open} onOpenChange={setOpen}>
      <Popover.Trigger asChild>
        <button
          type="button"
          data-wb-workspace
          aria-label={`Code Analyzer workspace: ${pillLabel}`}
          title={
            active?.path ??
            state?.statusMessage ??
            "Manage Code Analyzer Roslyn workspace"
          }
          className={cn(
            variant === "landing" ? landingTrigger : headerTrigger,
            focusRing,
          )}
        >
          {streamingOp || state?.status === "starting" ? (
            <Loader2
              className="size-3.5 flex-none animate-spin text-[var(--wb-amber)]"
              aria-hidden
            />
          ) : (
            <FolderGit2
              className="size-3.5 flex-none text-[var(--pg-dim)]"
              aria-hidden
            />
          )}
          <span
            className={cn(
              "min-w-0 truncate",
              variant === "header" && "hidden @[560px]:inline",
            )}
          >
            {pillLabel}
          </span>
          {active?.projectCount ? (
            <span
              className={cn(
                "flex-none font-mono text-[11px] text-[var(--pg-dim)]",
                variant === "header" && "hidden @[560px]:inline",
              )}
            >
              {variant === "landing" ? (
                <>
                  <span className="max-[479px]:hidden">
                    {active.projectCount} projects
                  </span>
                  <span className="min-[480px]:hidden">
                    {active.projectCount}p
                  </span>
                </>
              ) : (
                <span>{active.projectCount}p</span>
              )}
            </span>
          ) : null}
          <ChevronDown
            className={cn(
              "size-3.5 flex-none text-[var(--pg-dim)]",
              variant === "header" && "hidden @[560px]:block",
            )}
            aria-hidden
          />
        </button>
      </Popover.Trigger>

      <Popover.Portal container={portal}>
        <Popover.Content
          side="bottom"
          align={variant === "landing" ? "center" : "end"}
          sideOffset={8}
          collisionPadding={12}
          data-workspace-popover
          className="z-50 w-[min(92vw,440px)] rounded-[10px] border border-[var(--pg-line-strong)] bg-popover p-3.5 text-popover-foreground shadow-[0_16px_40px_-14px_var(--pg-shadow)] outline-none data-[state=open]:animate-in data-[state=open]:fade-in-0 data-[state=open]:zoom-in-95"
        >
          <div className="flex items-center justify-between gap-2 pb-2.5">
            <div className="min-w-0">
              <div className="flex items-center gap-2">
                <span className="font-display text-[13.5px] font-semibold text-foreground">
                  Code Analyzer Workspace
                </span>
                {state ? (
                  <span
                    className={cn(
                      "rounded-[4px] px-1.5 py-0.5 font-mono text-[10.5px]",
                      state.status === "ready"
                        ? "bg-[color-mix(in_srgb,var(--pg-fixed)_14%,transparent)] text-[var(--pg-fixed)]"
                        : state.status === "starting"
                          ? "bg-[var(--wb-amber-wash)] text-[var(--wb-amber)]"
                          : "bg-[var(--wb-red-wash)] text-[var(--wb-red)]",
                    )}
                  >
                    {state.status}
                  </span>
                ) : null}
              </div>
              <p className="mt-0.5 truncate text-[11.5px] text-[var(--pg-dim)]">
                {state?.providerName ?? "Glider Roslyn MCP"}
                {state?.statusMessage ? ` · ${state.statusMessage}` : ""}
              </p>
            </div>
            <button
              type="button"
              onClick={() => void refresh()}
              disabled={fetching}
              aria-label="Refresh workspace status"
              className={cn(
                "inline-flex size-7 flex-none items-center justify-center rounded-[6px] border border-[var(--pg-line)] text-[var(--pg-dim)] transition-colors hover:text-foreground disabled:opacity-40",
                focusRing,
              )}
            >
              <RefreshCw
                className={cn("size-3.5", fetching && "animate-spin")}
              />
            </button>
          </div>

          {error ? (
            <div className="mb-2.5 rounded-[6px] border border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] px-2.5 py-2 text-[12px] text-[var(--wb-red)]">
              {error}
            </div>
          ) : null}

          {/* Active workspace */}
          <div className="space-y-1.5">
            <div className="flex items-center justify-between text-[12px] font-medium text-[var(--pg-dim)]">
              <span>Active workspace</span>
              {state ? (
                <span className="inline-flex items-center gap-1 font-mono text-[10.5px]">
                  <Activity className="size-3" aria-hidden />
                  {watcherLabel}
                </span>
              ) : null}
            </div>
            {active ? (
              <div className="rounded-[8px] border border-[var(--pg-line-strong)] bg-[var(--pg-panel)] px-2.5 py-2 text-[12px]">
                <div className="flex items-start justify-between gap-2.5">
                  <div className="min-w-0 flex-1">
                    <div className="flex flex-wrap items-center gap-1.5">
                      <span className="truncate font-medium text-foreground">
                        {basenameOf(active.path) || active.name}
                      </span>
                      {active.projectCount != null ? (
                        <span className="font-mono text-[10.5px] text-[var(--pg-dim)] tabular-nums">
                          {active.projectCount} projects
                        </span>
                      ) : null}
                      {active.sdkStyleCount ? (
                        <span className="font-mono text-[10px] text-[var(--pg-faint)] tabular-nums">
                          ({active.sdkStyleCount} SDK)
                        </span>
                      ) : null}
                    </div>
                    <p
                      className="mt-0.5 truncate font-mono text-[10.5px] text-[var(--pg-faint)]"
                      title={active.path}
                    >
                      {active.path}
                    </p>
                  </div>

                  <div className="flex flex-none items-center gap-1">
                    <button
                      type="button"
                      disabled={streamingOp || !!busyAction}
                      onClick={() => void handleReload()}
                      data-code-analyzer-reload
                      title="Reload workspace compilations"
                      className={cn(
                        "inline-flex items-center gap-1 rounded-[4px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-2 py-0.5 text-[11px] font-medium text-foreground transition-colors hover:border-[var(--pg-line-strong)] disabled:opacity-40",
                        focusRing,
                      )}
                    >
                      {busyAction === "reload" ? (
                        <Loader2 className="size-3 animate-spin" />
                      ) : (
                        <RotateCw className="size-3" />
                      )}
                      Reload
                    </button>
                    <button
                      type="button"
                      disabled={streamingOp || !!busyAction}
                      onClick={() => void handleUnload()}
                      data-code-analyzer-unload
                      aria-label={`Unload ${active.name}`}
                      title="Unload workspace"
                      className={cn(
                        "inline-flex size-6 items-center justify-center rounded-[4px] border border-transparent text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line)] hover:text-foreground disabled:opacity-40",
                        focusRing,
                      )}
                    >
                      {busyAction === "unload" ? (
                        <Loader2 className="size-3 animate-spin" />
                      ) : (
                        <Trash2 className="size-3" />
                      )}
                    </button>
                  </div>
                </div>
              </div>
            ) : (
              <p className="rounded-[8px] border border-dashed border-[var(--pg-line)] px-2.5 py-2 text-[12px] text-[var(--pg-dim)]">
                {isDisabled
                  ? "Glider Roslyn MCP is disabled (start the host with CODE_ANALYZER_ENABLED=true to load a .NET workspace)."
                  : state?.status === "starting"
                    ? "Connecting to Glider MCP and loading default workspace..."
                    : "No workspace loaded yet."}
              </p>
            )}
          </div>

          {/* Load another .sln / .slnx / .csproj */}
          <form
            onSubmit={handleLoadSubmit}
            className="mt-3 space-y-2 border-t border-[var(--pg-line)] pt-3"
          >
            <label
              htmlFor="code-analyzer-workspace-path"
              className="block text-[12px] font-medium text-[var(--pg-dim)]"
            >
              Load .sln, .slnx, or .csproj
            </label>
            <div className="flex items-center gap-1.5">
              <input
                id="code-analyzer-workspace-path"
                type="text"
                value={pathInput}
                disabled={isDisabled || streamingOp || !!busyAction}
                onChange={(e) => setPathInput(e.target.value)}
                placeholder="D:\repo\MyApp.slnx"
                className={cn(
                  "h-8 min-w-0 flex-1 rounded-[6px] border border-[var(--pg-line)] bg-[var(--pg-surface)] px-2.5 font-mono text-[12px] text-foreground placeholder:text-[var(--pg-faint)] disabled:opacity-50",
                  focusRing,
                )}
              />
              <button
                type="submit"
                disabled={isDisabled || !pathInput.trim() || streamingOp || !!busyAction}
                data-code-analyzer-load-submit
                className={cn(
                  "inline-flex h-8 flex-none items-center gap-1 rounded-[6px] bg-primary px-2.5 text-[12px] font-medium text-primary-foreground transition-opacity hover:opacity-90 disabled:opacity-40",
                  focusRing,
                )}
              >
                {streamingOp ? (
                  <Loader2 className="size-3.5 animate-spin" />
                ) : (
                  <Plus className="size-3.5" />
                )}
                Load
              </button>
            </div>
          </form>

          {/* Live SSE-streamed A2UI OperationProgress rendered via StaticSurface */}
          {loadOps.length > 0 ? (
            <div
              className="mt-3 border-t border-[var(--pg-line)] pt-3"
              data-code-analyzer-load-progress
            >
              <StaticSurface
                ops={loadOps}
                catalogId={CODE_ANALYZER_CATALOG_ID}
                status={loadStatus}
              />
            </div>
          ) : null}
        </Popover.Content>
      </Popover.Portal>
    </Popover.Root>
  );
}
