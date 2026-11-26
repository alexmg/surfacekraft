"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import type { FormEvent } from "react";
import { Popover } from "radix-ui";
import {
  Check,
  ChevronDown,
  FolderGit2,
  Loader2,
  Plus,
  RefreshCw,
  ShieldAlert,
  ShieldCheck,
  Trash2,
  X,
} from "lucide-react";
import { CODELENS_CATALOG_ID } from "@/a2ui/codelens/ids";
import { StaticSurface } from "@/components/app/static-surface";
import type { A2UIOp } from "@/lib/run-store";
import { cn } from "@/lib/utils";

type SolutionInfo = {
  name: string;
  path: string;
  isActive: boolean;
  isTrusted: boolean;
  projectCount?: number | null;
  projects?: string[] | null;
};

type SolutionStatePayload = {
  status: "disabled" | "starting" | "ready" | "unavailable";
  statusMessage?: string | null;
  defaultSolutionPath?: string | null;
  activeSolution?: SolutionInfo | null;
  solutions: SolutionInfo[];
  trustedPaths: string[];
};

type LoadSseEvent =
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
      state?: SolutionStatePayload;
    };

function basenameOf(filePath?: string | null): string {
  if (!filePath) return "";
  const parts = filePath.split(/[\\/]/).filter(Boolean);
  return parts[parts.length - 1] ?? filePath;
}

const focusRing =
  "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--wb-violet-ring)]";

const landingTrigger =
  "inline-flex h-8 max-w-full items-center gap-2 rounded-full border border-[var(--pg-line-strong)] bg-[var(--pg-panel)] px-3 text-[12.5px] font-medium text-foreground shadow-[0_6px_20px_-14px_var(--pg-shadow)] transition-[border-color,background-color] hover:border-[oklch(var(--ink)/24%)] dark:hover:border-white/25";

const headerTrigger =
  "inline-flex h-8 min-w-0 shrink overflow-hidden max-w-[16rem] items-center gap-1.5 rounded-lg border border-[var(--pg-line)] bg-[var(--pg-panel)] px-2.5 text-[12.5px] font-medium text-foreground transition-[border-color,background-color] hover:border-[var(--pg-line-strong)] max-[479px]:max-w-[10.5rem]";

/**
 * Solution switcher pill & popover for the Roslyn CodeLens catalog.
 * Lists loaded solutions, supports switching/unloading, loads any local `.sln`/`.slnx`
 * with live SSE-streamed A2UI `OperationProgress` ops inside `StaticSurface`,
 * and gates `trust_solution` behind an explicit confirmation modal.
 */
export function SolutionSwitcher({
  portal,
  variant = "header",
}: {
  portal: HTMLElement | null;
  variant?: "landing" | "header";
}) {
  const [open, setOpen] = useState(false);
  const [state, setState] = useState<SolutionStatePayload | null>(null);
  const [fetching, setFetching] = useState(false);
  const [busyAction, setBusyAction] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const [pathInput, setPathInput] = useState("");
  const [includeInput, setIncludeInput] = useState("");
  const [showInclude, setShowInclude] = useState(false);
  const [loadingSolution, setLoadingSolution] = useState(false);
  const [loadOps, setLoadOps] = useState<A2UIOp[]>([]);
  const [loadStatus, setLoadStatus] = useState<"streaming" | "ready">("ready");
  const loadAbortRef = useRef<AbortController | null>(null);

  const [trustTarget, setTrustTarget] = useState<SolutionInfo | null>(null);
  const [trustBusy, setTrustBusy] = useState(false);

  const refresh = useCallback(async () => {
    setFetching(true);
    try {
      const res = await fetch("/api/codelens/solutions", { cache: "no-store" });
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
      const data = (await res.json()) as SolutionStatePayload;
      setState(data);
      setError(null);
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "Failed to query solutions.",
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
      loadAbortRef.current?.abort();
    };
  }, []);

  useEffect(() => {
    if (!trustTarget) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape" && !trustBusy) {
        e.preventDefault();
        setTrustTarget(null);
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [trustTarget, trustBusy]);

  const active =
    state?.activeSolution ??
    state?.solutions.find((s) => s.isActive) ??
    null;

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
            : "Solution";

  const handleSwitch = async (sol: SolutionInfo) => {
    setBusyAction(`switch:${sol.path}`);
    setError(null);
    try {
      const res = await fetch("/api/codelens/solutions/active", {
        method: "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify({ nameOrPath: sol.path || sol.name }),
      });
      const body = (await res.json()) as {
        ok?: boolean;
        error?: string;
        state?: SolutionStatePayload;
      };
      if (body.state) setState(body.state);
      if (!res.ok || body.ok === false) {
        setError(body.error ?? "Failed to switch active solution.");
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : "Switch request failed.");
    } finally {
      setBusyAction(null);
    }
  };

  const handleUnload = async (sol: SolutionInfo) => {
    setBusyAction(`unload:${sol.path}`);
    setError(null);
    try {
      const res = await fetch("/api/codelens/solutions/unload", {
        method: "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify({ nameOrPath: sol.path || sol.name }),
      });
      const body = (await res.json()) as {
        ok?: boolean;
        error?: string;
        state?: SolutionStatePayload;
      };
      if (body.state) setState(body.state);
      if (!res.ok || body.ok === false) {
        setError(body.error ?? "Failed to unload solution.");
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : "Unload request failed.");
    } finally {
      setBusyAction(null);
    }
  };

  const handleLoadSubmit = async (e: FormEvent) => {
    e.preventDefault();
    const trimmed = pathInput.trim();
    if (!trimmed || loadingSolution) return;

    loadAbortRef.current?.abort();
    const ctl = new AbortController();
    loadAbortRef.current = ctl;

    setLoadingSolution(true);
    setError(null);
    setLoadOps([]);
    setLoadStatus("streaming");

    const include = includeInput
      .split(",")
      .map((s) => s.trim())
      .filter(Boolean);

    try {
      const res = await fetch("/api/codelens/solutions/load", {
        method: "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify({
          path: trimmed,
          ...(include.length > 0 ? { include } : {}),
        }),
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
              const ev = JSON.parse(raw) as LoadSseEvent;
              if (ev.type === "a2ui" && ev.op) {
                setLoadOps((prev) => [...prev, ev.op]);
                setLoadStatus(ev.status === "ready" ? "ready" : "streaming");
              } else if (ev.type === "result") {
                if (ev.state) setState(ev.state);
                setLoadStatus("ready");
                if (!ev.ok && ev.error) {
                  setError(ev.error);
                } else if (ev.ok) {
                  setPathInput("");
                  setIncludeInput("");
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
          err instanceof Error ? err.message : "Failed to load solution.",
        );
      }
      setLoadStatus("ready");
    } finally {
      setLoadingSolution(false);
    }
  };

  const confirmTrust = async () => {
    if (!trustTarget || trustBusy) return;
    setTrustBusy(true);
    setError(null);
    try {
      const res = await fetch("/api/codelens/solutions/trust", {
        method: "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify({ path: trustTarget.path, scope: "session" }),
      });
      const body = (await res.json()) as {
        ok?: boolean;
        error?: string;
        state?: SolutionStatePayload;
      };
      if (body.state) setState(body.state);
      if (!res.ok || body.ok === false) {
        setError(body.error ?? "Failed to trust solution.");
      } else {
        setTrustTarget(null);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : "Trust request failed.");
    } finally {
      setTrustBusy(false);
    }
  };

  return (
    <>
      <Popover.Root open={open} onOpenChange={setOpen}>
        <Popover.Trigger asChild>
          <button
            type="button"
            data-wb-solution
            aria-label={`CodeLens solution: ${pillLabel}`}
            title={
              active?.path ??
              state?.statusMessage ??
              "Manage Roslyn CodeLens workspace solutions"
            }
            className={cn(
              variant === "landing" ? landingTrigger : headerTrigger,
              focusRing,
            )}
          >
            {loadingSolution || state?.status === "starting" ? (
              <Loader2
                className="size-3.5 flex-none animate-spin text-[var(--wb-amber)]"
                aria-hidden
              />
            ) : active && !active.isTrusted ? (
              <ShieldAlert
                className="size-3.5 flex-none text-[var(--wb-amber)]"
                aria-hidden
              />
            ) : (
              <FolderGit2
                className="size-3.5 flex-none text-[var(--pg-dim)]"
                aria-hidden
              />
            )}
            <span className="min-w-0 truncate">{pillLabel}</span>
            {active?.projectCount ? (
              <span className="flex-none font-mono text-[11px] text-[var(--pg-dim)]">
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
                  <span className="hidden @[460px]:inline">
                    {active.projectCount}p
                  </span>
                )}
              </span>
            ) : null}
            {variant === "landing" && active && !active.isTrusted ? (
              <span className="flex-none rounded-full border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] px-1.5 py-0 font-mono text-[10px] text-[var(--wb-amber)] max-[479px]:hidden">
                untrusted
              </span>
            ) : null}
            <ChevronDown
              className="size-3.5 flex-none text-[var(--pg-dim)]"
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
            data-solution-popover
            className="z-50 w-[min(92vw,440px)] rounded-xl border border-[var(--pg-line)] bg-popover p-3.5 text-popover-foreground shadow-[0_16px_40px_-14px_var(--pg-shadow)] outline-none data-[state=open]:animate-in data-[state=open]:fade-in-0 data-[state=open]:zoom-in-95"
          >
            <div className="flex items-center justify-between gap-2 pb-2.5">
              <div className="min-w-0">
                <div className="flex items-center gap-2">
                  <span className="text-[13.5px] font-semibold text-foreground">
                    Roslyn Workspace
                  </span>
                  {state ? (
                    <span
                      className={cn(
                        "rounded px-1.5 py-0.5 font-mono text-[10.5px]",
                        state.status === "ready"
                          ? "bg-[color-mix(in_oklch,var(--pg-fixed)_14%,transparent)] text-[var(--pg-fixed)]"
                          : state.status === "starting"
                            ? "bg-[var(--wb-amber-wash)] text-[var(--wb-amber)]"
                            : "bg-[var(--wb-red-wash)] text-[var(--wb-red)]",
                      )}
                    >
                      {state.status}
                    </span>
                  ) : null}
                </div>
                {state?.statusMessage ? (
                  <p className="mt-0.5 truncate text-[11.5px] text-[var(--pg-dim)]">
                    {state.statusMessage}
                  </p>
                ) : null}
              </div>
              <button
                type="button"
                onClick={() => void refresh()}
                disabled={fetching}
                aria-label="Refresh solution status"
                className={cn(
                  "inline-flex size-7 flex-none items-center justify-center rounded-md border border-[var(--pg-line)] text-[var(--pg-dim)] transition-colors hover:text-foreground disabled:opacity-40",
                  focusRing,
                )}
              >
                <RefreshCw
                  className={cn("size-3.5", fetching && "animate-spin")}
                />
              </button>
            </div>

            {error ? (
              <div className="mb-2.5 rounded-lg border border-[var(--wb-red-line)] bg-[var(--wb-red-wash)] px-2.5 py-2 text-[12px] text-[var(--wb-red)]">
                {error}
              </div>
            ) : null}

            {/* Loaded solutions */}
            <div className="space-y-1.5">
              <div className="text-[12px] font-medium text-[var(--pg-dim)]">
                Loaded solutions ({state?.solutions.length ?? 0})
              </div>
              {state?.solutions.length ? (
                <ul className="max-h-48 space-y-1.5 overflow-y-auto pr-0.5">
                  {state.solutions.map((sol) => {
                    const isSwitching = busyAction === `switch:${sol.path}`;
                    const isUnloading = busyAction === `unload:${sol.path}`;
                    return (
                      <li
                        key={sol.path}
                        className={cn(
                          "rounded-lg border px-2.5 py-2 text-[12px] transition-colors",
                          sol.isActive
                            ? "border-[var(--pg-line-strong)] bg-[var(--pg-panel)]"
                            : "border-[var(--pg-line)] bg-[var(--pg-surface)]",
                        )}
                      >
                        <div className="flex items-start justify-between gap-2.5">
                          <div className="min-w-0 flex-1">
                            <div className="flex flex-wrap items-center gap-1.5">
                              <span className="truncate font-medium text-foreground">
                                {basenameOf(sol.path) || sol.name}
                              </span>
                              {sol.isActive ? (
                                <span className="inline-flex items-center gap-0.5 rounded bg-[color-mix(in_oklch,var(--pg-fixed)_14%,transparent)] px-1.5 py-0 font-mono text-[10px] text-[var(--pg-fixed)]">
                                  <Check className="size-2.5" />
                                  active
                                </span>
                              ) : null}
                              {sol.projectCount != null ? (
                                <span className="font-mono text-[10.5px] text-[var(--pg-dim)]">
                                  {sol.projectCount} projects
                                </span>
                              ) : null}
                            </div>
                            <p
                              className="mt-0.5 truncate font-mono text-[10.5px] text-[var(--pg-faint)]"
                              title={sol.path}
                            >
                              {sol.path}
                            </p>
                          </div>

                          <div className="flex flex-none items-center gap-1">
                            {sol.isTrusted ? (
                              <span
                                title="Analyzers trusted"
                                className="inline-flex items-center gap-1 rounded border border-[var(--pg-line)] px-1.5 py-0.5 font-mono text-[10px] text-[var(--pg-fixed)]"
                              >
                                <ShieldCheck className="size-3" />
                                trusted
                              </span>
                            ) : (
                              <button
                                type="button"
                                onClick={() => setTrustTarget(sol)}
                                title="Analyzers and source generators require explicit session trust before diagnostics run"
                                className={cn(
                                  "inline-flex items-center gap-1 rounded border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] px-1.5 py-0.5 font-mono text-[10px] text-[var(--wb-amber)] transition-colors hover:brightness-110",
                                  focusRing,
                                )}
                              >
                                <ShieldAlert className="size-3" />
                                Trust
                              </button>
                            )}
                            {!sol.isActive ? (
                              <button
                                type="button"
                                disabled={!!busyAction}
                                onClick={() => void handleSwitch(sol)}
                                className={cn(
                                  "rounded border border-[var(--pg-line)] bg-[var(--pg-panel)] px-2 py-0.5 text-[11px] font-medium text-foreground transition-colors hover:border-[var(--pg-line-strong)] disabled:opacity-40",
                                  focusRing,
                                )}
                              >
                                {isSwitching ? "..." : "Switch"}
                              </button>
                            ) : null}
                            {state.solutions.length > 1 ? (
                              <button
                                type="button"
                                disabled={!!busyAction}
                                onClick={() => void handleUnload(sol)}
                                aria-label={`Unload ${sol.name}`}
                                title="Unload solution"
                                className={cn(
                                  "inline-flex size-6 items-center justify-center rounded border border-transparent text-[var(--pg-dim)] transition-colors hover:border-[var(--pg-line)] hover:text-foreground disabled:opacity-40",
                                  focusRing,
                                )}
                              >
                                {isUnloading ? (
                                  <Loader2 className="size-3 animate-spin" />
                                ) : (
                                  <Trash2 className="size-3" />
                                )}
                              </button>
                            ) : null}
                          </div>
                        </div>
                      </li>
                    );
                  })}
                </ul>
              ) : (
                <p className="rounded-lg border border-dashed border-[var(--pg-line)] px-2.5 py-2 text-[12px] text-[var(--pg-dim)]">
                  {state?.status === "starting"
                    ? "Connecting to roslyn-codelens-mcp and loading default solution..."
                    : "No solutions loaded yet."}
                </p>
              )}
            </div>

            {/* Load another .sln / .slnx */}
            <form
              onSubmit={handleLoadSubmit}
              className="mt-3 space-y-2 border-t border-[var(--pg-line)] pt-3"
            >
              <div className="flex items-center justify-between">
                <label
                  htmlFor="codelens-solution-path"
                  className="text-[12px] font-medium text-[var(--pg-dim)]"
                >
                  Load .sln or .slnx
                </label>
                <button
                  type="button"
                  onClick={() => setShowInclude((s) => !s)}
                  className="text-[11px] text-[var(--pg-dim)] underline-offset-2 hover:text-foreground hover:underline"
                >
                  {showInclude ? "Hide filter" : "+ Project filter"}
                </button>
              </div>
              <div className="flex items-center gap-1.5">
                <input
                  id="codelens-solution-path"
                  type="text"
                  value={pathInput}
                  onChange={(e) => setPathInput(e.target.value)}
                  placeholder="D:\repo\MyApp.slnx"
                  className={cn(
                    "h-8 min-w-0 flex-1 rounded-lg border border-[var(--pg-line)] bg-[var(--pg-panel)] px-2.5 font-mono text-[12px] text-foreground placeholder:text-[var(--pg-faint)]",
                    focusRing,
                  )}
                />
                <button
                  type="submit"
                  disabled={!pathInput.trim() || loadingSolution}
                  data-codelens-load-submit
                  className={cn(
                    "inline-flex h-8 flex-none items-center gap-1 rounded-lg bg-foreground px-2.5 text-[12px] font-medium text-background transition-opacity hover:opacity-90 disabled:opacity-40",
                    focusRing,
                  )}
                >
                  {loadingSolution ? (
                    <Loader2 className="size-3.5 animate-spin" />
                  ) : (
                    <Plus className="size-3.5" />
                  )}
                  Load
                </button>
              </div>
              {showInclude ? (
                <input
                  type="text"
                  value={includeInput}
                  onChange={(e) => setIncludeInput(e.target.value)}
                  placeholder="Optional include globs, comma-separated (e.g. *Core*,*Api*)"
                  aria-label="Include project globs"
                  className={cn(
                    "h-7 w-full rounded-lg border border-[var(--pg-line)] bg-[var(--pg-panel)] px-2.5 font-mono text-[11.5px] text-foreground placeholder:text-[var(--pg-faint)]",
                    focusRing,
                  )}
                />
              ) : null}
            </form>

            {/* Live SSE-streamed A2UI OperationProgress rendered via StaticSurface */}
            {loadOps.length > 0 ? (
              <div
                className="mt-3 border-t border-[var(--pg-line)] pt-3"
                data-codelens-load-progress
              >
                <StaticSurface
                  ops={loadOps}
                  catalogId={CODELENS_CATALOG_ID}
                  status={loadStatus}
                />
              </div>
            ) : null}
          </Popover.Content>
        </Popover.Portal>
      </Popover.Root>

      {/* Explicit user confirmation modal for trust_solution */}
      {trustTarget ? (
        <div
          className="fixed inset-0 z-[60] flex items-center justify-center bg-black/50 p-4 backdrop-blur-[2px]"
          onMouseDown={(e) => {
            if (e.target === e.currentTarget && !trustBusy)
              setTrustTarget(null);
          }}
        >
          <div
            role="dialog"
            aria-modal="true"
            aria-labelledby="trust-modal-title"
            data-codelens-trust-modal
            className="w-full max-w-[460px] rounded-2xl border border-[var(--pg-line-strong)] bg-[var(--pg-bg)] p-5 text-foreground shadow-[0_24px_60px_-20px_var(--pg-shadow)]"
          >
            <div className="flex items-start justify-between gap-3">
              <div className="flex items-start gap-2.5">
                <span className="flex size-9 flex-none items-center justify-center rounded-lg border border-[var(--wb-amber-line)] bg-[var(--wb-amber-wash)] text-[var(--wb-amber)]">
                  <ShieldAlert className="size-4.5" />
                </span>
                <div>
                  <h2
                    id="trust-modal-title"
                    className="text-[15px] font-semibold"
                  >
                    Trust solution analyzers?
                  </h2>
                  <p className="mt-1 text-[13px] leading-snug text-[var(--pg-dim)]">
                    Running <code className="font-mono">get_diagnostics</code>{" "}
                    executes analyzer and source-generator assemblies referenced
                    by this workspace inside the local{" "}
                    <code className="font-mono">roslyn-codelens-mcp</code>{" "}
                    process.
                  </p>
                </div>
              </div>
              <button
                type="button"
                disabled={trustBusy}
                onClick={() => setTrustTarget(null)}
                aria-label="Cancel trust dialog"
                className={cn(
                  "inline-flex size-7 flex-none items-center justify-center rounded-md text-[var(--pg-dim)] hover:text-foreground",
                  focusRing,
                )}
              >
                <X className="size-4" />
              </button>
            </div>

            <div className="mt-3 rounded-lg border border-[var(--pg-line)] bg-[var(--pg-panel)] px-3 py-2 font-mono text-[11.5px] break-all text-foreground/90">
              {trustTarget.path}
            </div>

            <div className="mt-4 flex justify-end gap-2">
              <button
                type="button"
                disabled={trustBusy}
                onClick={() => setTrustTarget(null)}
                className={cn(
                  "h-8 rounded-lg border border-[var(--pg-line)] px-3 text-[12.5px] font-medium text-[var(--pg-dim)] transition-colors hover:text-foreground",
                  focusRing,
                )}
              >
                Cancel
              </button>
              <button
                type="button"
                disabled={trustBusy}
                onClick={() => void confirmTrust()}
                data-codelens-trust-confirm
                className={cn(
                  "inline-flex h-8 items-center gap-1.5 rounded-lg bg-foreground px-3 text-[12.5px] font-medium text-background transition-opacity hover:opacity-90 disabled:opacity-50",
                  focusRing,
                )}
              >
                {trustBusy ? (
                  <Loader2 className="size-3.5 animate-spin" />
                ) : (
                  <ShieldCheck className="size-3.5" />
                )}
                Trust for this session
              </button>
            </div>
          </div>
        </div>
      ) : null}
    </>
  );
}
