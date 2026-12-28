"use client";

import { useEffect, useRef } from "react";
import type { Message } from "@ag-ui/client";
import {
  AguiErrorCode,
  useAgent,
  useAguiClient,
} from "@/lib/agui-client";
import { runStore } from "@/lib/run-store";
import type { RunRecord } from "@/lib/run-store";
import { useMode } from "./providers";

type Pipeline = { stage: string; t: number; [k: string]: unknown };

function safeHttpUrl(raw: unknown): string | null {
  if (typeof raw !== "string") return null;
  const trimmed = raw.trim();
  if (!trimmed) return null;
  try {
    const parsed = new URL(trimmed);
    return parsed.protocol === "http:" || parsed.protocol === "https:"
      ? parsed.toString()
      : null;
  } catch {
    return null;
  }
}

/** Per-catalog session chat storage so switching catalogs or reloading preserves each workspace thread until New chat. */
const CHAT_KEY_PREFIX = "a2ui-playground-chat";

function chatKeyFor(catalogId?: string): string {
  return catalogId ? `${CHAT_KEY_PREFIX}:${catalogId}` : CHAT_KEY_PREFIX;
}

/** Forgets the chat saved for the active catalog (New chat). */
export function forgetChat(catalogId?: string) {
  try {
    sessionStorage.removeItem(chatKeyFor(catalogId));
    if (!catalogId || catalogId === "playground") {
      sessionStorage.removeItem(CHAT_KEY_PREFIX);
    }
  } catch {}
}

/** Failures the browser sees itself (the request never reached the agent, or broke on the way), in visitor words. */
const RUN_FAILURES: Partial<Record<string, string>> = {
  [AguiErrorCode.AGENT_RUN_FAILED]:
    "Couldn't reach the playground server. Check your connection and try again.",
  [AguiErrorCode.AGENT_RUN_FAILED_EVENT]:
    "Couldn't reach the playground server. Check your connection and try again.",
  [AguiErrorCode.AGENT_RUN_ERROR_EVENT]:
    "The model stopped answering. Try again.",
  [AguiErrorCode.AGENT_THREAD_LOCKED]:
    "The agent is still busy with the last request. Try again in a moment.",
};

/** A run refused by the server (429 rate limit, 413 payload too large): its JSON says why, in visitor words. */
function refusal(error: unknown) {
  const { status, payload } = (error ?? {}) as {
    status?: number;
    payload?: { error?: unknown };
  };
  if (status !== 429 && status !== 413) return undefined;
  if (typeof payload?.error === "string") return payload.error;
  return status === 429
    ? "You're sending a lot of requests. Try again in a minute."
    : "This chat is too long to send. Open the playground in a new tab to start over.";
}

/** The prompt of the latest user message, or what a surface click reads as, and that message's id. */
function lastPrompt(messages: ReadonlyArray<Message> | undefined) {
  const last = messages?.[messages.length - 1];
  return last?.role === "user" && typeof last.content === "string"
    ? { prompt: last.content, messageId: last.id }
    : { prompt: "Surface action", messageId: undefined };
}

function startRunFromWindow({
  prompt,
  messageId,
}: {
  prompt: string;
  messageId?: string;
}) {
  const w = window as {
    __a2uiMode?: string;
    __a2uiRail?: string;
    __a2uiModel?: string;
    __a2uiFormat?: string;
    __a2uiValidationMode?: "repair" | "strict";
    __a2uiCatalogUri?: string;
  };
  return runStore.startRun(prompt, String(w.__a2uiMode ?? "compose"), {
    rail: w.__a2uiRail,
    model: w.__a2uiModel,
    format: w.__a2uiFormat,
    validationMode: w.__a2uiValidationMode === "strict" ? "strict" : "repair",
    catalogId: w.__a2uiCatalogUri,
    messageId,
  });
}

/**
 * Subscribes to the agent's AG-UI event stream and turns it into the
 * playground timeline. Server-side marks arrive as CUSTOM `a2ui.pipeline`
 * events; client-side paint is recorded by the surface mirror. It also keeps
 * the chat in sessionStorage, so the chat and the inspector come back together.
 */
export function AgentTap() {
  const { agent, isReady } = useAgent({ agentId: "default" });
  const { client } = useAguiClient();
  const { catalogId } = useMode();
  // Runs whose RUN_STARTED has arrived (or that never will). A run sent by `useSend` is recorded before it
  // starts, and can be stopped before its RUN_STARTED arrives: that late RUN_STARTED is still its own.
  const started = useRef(new Set<string>()).current;

  // Per-catalog chat preserved across catalog switches and reloads until the user explicitly clicks New chat.
  useEffect(() => {
    if (!agent || !isReady) return;
    const storageKey = chatKeyFor(catalogId);
    if (!agent.messages.length) {
      let saved: Message[] | null = null;
      try {
        saved = JSON.parse(
          sessionStorage.getItem(storageKey) ??
            (catalogId === "playground"
              ? sessionStorage.getItem(CHAT_KEY_PREFIX)
              : null) ??
            "null",
        );
      } catch {}
      if (Array.isArray(saved) && saved.length) agent.setMessages(saved);
      // Nothing to bring back: the inspector starts over with the chat.
      else runStore.reset();
    }
    let timer = 0;
    const save = () => {
      try {
        sessionStorage.setItem(storageKey, JSON.stringify(agent.messages));
      } catch {}
    };
    const later = () => {
      clearTimeout(timer);
      timer = window.setTimeout(save, 300);
    };
    const sub = agent.subscribe({
      onMessagesChanged: later,
      onRunFinalized: later,
    });
    return () => {
      clearTimeout(timer);
      save();
      sub.unsubscribe();
      // Leaving mid-run stops the run, so the chat and the inspector come back with the same stopped run.
      const cur = runStore.current();
      if (cur?.status === "running") runStore.endRun(cur.id, "stopped");
      if (agent.isRunning) client.stopAgent({ agent });
    };
  }, [agent, isReady, client, catalogId]);

  // A run that fails before or outside the agent's own stream (network, server error).
  useEffect(() => {
    const sub = client.subscribe({
      onError: ({ code, error, context }) => {
        const message = refusal(error) ?? RUN_FAILURES[code];
        if (!message || (context?.agentId && context.agentId !== "default"))
          return;
        const cur = runStore.current();
        if (cur?.status === "running") {
          // Its RUN_STARTED never comes: marked as started, the next run's RUN_STARTED is not read as this run's.
          started.add(cur.id);
          return runStore.endRun(cur.id, "error", message);
        }
        // Already ended (stopped, or a second report of the same failure).
        if (cur && cur.status !== "done") return;
        const id = startRunFromWindow(
          lastPrompt(client.getAgent("default")?.messages),
        );
        started.add(id);
        runStore.endRun(id, "error", message);
      },
    });
    return () => sub.unsubscribe();
  }, [client, started]);

  useEffect(() => {
    if (!agent) return;
    const sub = agent.subscribe({
      onEvent: ({ event }) => {
        if ((event as { type?: string }).type === "RUN_STARTED") {
          const cur = runStore.current();
          if (cur && (cur.status === "running" || !started.has(cur.id))) {
            started.add(cur.id);
            // Stop pressed while the request was still being set up does nothing in the client: stop it now that it runs.
            if (cur.status === "stopped")
              setTimeout(() => client.stopAgent({ agent }), 0);
          }
          // A click on a surface starts its run with the user message A2uiSurfaceView writes for the action.
          else started.add(startRunFromWindow(lastPrompt(agent.messages)));
        }
        const run = runStore.current();
        if (!run || run.status !== "running") return;
        const e = event as unknown as Record<string, any>;
        if (e.type === "REASONING_START") {
          const wasActive = Boolean(run.reasoning?.active);
          runStore.patchRun(run.id, (r) => {
            const now = Math.round(performance.now() - r.startedAt);
            const prev = r.reasoning;
            const sep =
              prev && !prev.active && prev.text.length > 0 && !prev.text.endsWith("\n")
                ? "\n\n"
                : "";
            return {
              reasoning: {
                active: true,
                text: `${prev?.text ?? ""}${sep}`,
                encryptedCount: prev?.encryptedCount ?? 0,
                tStart: prev?.tStart ?? now,
                tEnd: null,
              },
            };
          });
          if (!wasActive) {
            runStore.addEvent({
              kind: "reasoning",
              label: "Thinking",
              tone: "muted",
            });
          }
        } else if (
          e.type === "REASONING_MESSAGE_CONTENT" ||
          e.type === "REASONING_MESSAGE_CHUNK"
        ) {
          const delta = typeof e.delta === "string" ? e.delta : "";
          if (delta) {
            const wasActive = Boolean(run.reasoning?.active);
            runStore.patchRun(run.id, (r) => {
              const now = Math.round(performance.now() - r.startedAt);
              const prev = r.reasoning;
              return {
                reasoning: {
                  active: true,
                  text: `${prev?.text ?? ""}${delta}`,
                  encryptedCount: prev?.encryptedCount ?? 0,
                  tStart: prev?.tStart ?? now,
                  tEnd: null,
                },
              };
            });
            if (!wasActive && !run.reasoning?.tStart) {
              runStore.addEvent({
                kind: "reasoning",
                label: "Thinking",
                tone: "muted",
              });
            }
          }
        } else if (e.type === "REASONING_ENCRYPTED_VALUE") {
          runStore.patchRun(run.id, (r) => {
            const now = Math.round(performance.now() - r.startedAt);
            const prev = r.reasoning;
            return {
              reasoning: {
                active: prev?.active ?? true,
                text: prev?.text ?? "",
                encryptedCount: (prev?.encryptedCount ?? 0) + 1,
                tStart: prev?.tStart ?? now,
                tEnd: prev?.tEnd ?? null,
              },
            };
          });
        } else if (
          e.type === "REASONING_MESSAGE_END" ||
          e.type === "REASONING_END"
        ) {
          runStore.patchRun(run.id, (r) => {
            if (!r.reasoning) return {};
            const now = Math.round(performance.now() - r.startedAt);
            return {
              reasoning: {
                ...r.reasoning,
                active: false,
                tEnd: r.reasoning.tEnd ?? now,
              },
            };
          });
        }
        if (e.type === "CUSTOM" && e.name === "surfacekraft.routing") {
          const v = (e.value ?? {}) as Record<string, unknown>;
          const mode = typeof v.mode === "string" ? v.mode : "a2ui";
          const visualization =
            typeof v.visualization === "string" ? v.visualization : "";
          const source = typeof v.source === "string" ? v.source : "router";
          const elapsedMs =
            typeof v.elapsedMs === "number" ? `${v.elapsedMs}ms` : "";
          const resolvedProtocol =
            mode === "mcp_apps"
              ? "mcp-apps"
              : mode === "open_generative_ui"
                ? "intelligent-ui"
                : mode === "text"
                  ? "text"
                  : "a2ui";
          const label =
            resolvedProtocol === "mcp-apps"
              ? "Routed to MCP Apps"
              : resolvedProtocol === "intelligent-ui"
                ? "Routed to Intelligent UI"
                : resolvedProtocol === "text"
                  ? "Routed to Text"
                  : "Routed to A2UI";
          const detail = [visualization, source, elapsedMs]
            .filter(Boolean)
            .join(" · ");
          runStore.patchRun(run.id, {
            router: source,
            resolvedProtocol,
            routingReason: detail || null,
            ...(resolvedProtocol === "text" ? { path: "text" } : {}),
          });
          runStore.addEvent({
            kind: "route",
            label,
            detail,
            tone:
              resolvedProtocol === "mcp-apps"
                ? "data"
                : resolvedProtocol === "intelligent-ui"
                  ? "dynamic"
                  : "muted",
          });
        }
        if (
          e.type === "ACTIVITY_SNAPSHOT" &&
          e.activityType === "mcp-app"
        ) {
          const c = (e.content ?? {}) as Record<string, unknown>;
          const toolName =
            typeof c.toolName === "string" ? c.toolName : "tool";
          const resourceUri =
            typeof c.resourceUri === "string" ? c.resourceUri : "";
          runStore.patchRun(run.id, { resolvedProtocol: "mcp-apps" });
          runStore.addEvent({
            kind: "mcp-app",
            label: `MCP App · ${toolName}`,
            detail: resourceUri || undefined,
            tone: "paint",
          });
        }
        if (e.type === "ACTIVITY_DELTA" && e.activityType === "mcp-app") {
          runStore.addEvent({
            kind: "mcp-app",
            label: "MCP App tool result",
            detail: typeof e.messageId === "string" ? e.messageId : undefined,
            tone: "data",
          });
        }
        if (e.type === "CUSTOM" && e.name === "a2ui.pipeline") {
          const v = e.value as Pipeline;
          switch (v.stage) {
            case "run:start": {
              const nextStrict =
                typeof v.strict === "boolean"
                  ? v.strict
                  : v.validationMode === "strict"
                    ? true
                    : v.validationMode === "repair"
                      ? false
                      : undefined;
              const nextValidationMode =
                v.validationMode === "strict" || v.validationMode === "repair"
                  ? v.validationMode
                  : nextStrict === true
                    ? "strict"
                    : nextStrict === false
                      ? "repair"
                      : undefined;
              runStore.patchRun(run.id, {
                model: String(v.model),
                format: String(v.format),
                router: String(v.router),
                composer: String(v.composer),
                ...(nextValidationMode
                  ? { validationMode: nextValidationMode }
                  : {}),
                ...(nextStrict !== undefined ? { strict: nextStrict } : {}),
                ...(typeof v.maxCompileRetries === "number"
                  ? { maxCompileRetries: v.maxCompileRetries }
                  : {}),
                ...(typeof v.enableFallback === "boolean"
                  ? { enableFallback: v.enableFallback }
                  : {}),
                ...(typeof v.catalogId === "string" && v.catalogId
                  ? { catalogId: v.catalogId }
                  : {}),
                ...(typeof v.traceId === "string" && v.traceId
                  ? { traceId: v.traceId }
                  : {}),
                ...(safeHttpUrl(v.traceUrl)
                  ? { traceUrl: safeHttpUrl(v.traceUrl) }
                  : {}),
              });
              break;
            }
            case "route:start":
              runStore.addEvent({
                kind: "route",
                label: "Choosing how to answer",
                detail: String(v.model),
                tone: "muted",
              });
              break;
            case "route:decided": {
              const kind = v.kind as "fixed" | "dynamic" | "data";
              const label =
                kind === "fixed"
                  ? "Template picked"
                  : kind === "dynamic"
                    ? "Building a new UI"
                    : "Live data needed";
              const how =
                kind === "fixed"
                  ? "the model fills in data only"
                  : kind === "dynamic"
                    ? "the model lays out the components"
                    : "fetched first";
              runStore.addEvent({
                kind: "tool",
                label,
                detail: `${how}, tool ${v.tool}`,
                tone: kind,
              });
              if (kind !== "data")
                runStore.patchRun(run.id, { path: kind, tool: String(v.tool) });
              break;
            }
            case "iui:validation": {
              const issues = Array.isArray(v.issues)
                ? (v.issues as { code?: string; severity?: string }[])
                : [];
              if (issues.length > 0) {
                runStore.addEvent({
                  kind: "tool",
                  label: "Widget guardrails",
                  detail: issues.map((i) => `${i.code} (${i.severity})`).join(", "),
                  tone: issues.some((i) => i.severity === "error") ? "error" : "muted",
                });
              }
              break;
            }
            case "iui:widget": {
              const title =
                typeof v.title === "string" && v.title ? ` · ${v.title}` : "";
              runStore.addEvent({
                kind: "paint",
                label: `Widget ready${title}`,
                detail: `${v.streamed ? "streamed" : "buffered"} · ${v.ms}ms`,
                tone: "paint",
              });
              break;
            }
            case "data:start": {
              const toolName =
                typeof v.tool === "string" && v.tool
                  ? v.tool
                  : Array.isArray(v.tools)
                    ? (v.tools as string[]).join(", ")
                    : "";
              const rawTool =
                typeof v.rawTool === "string" && v.rawTool
                  ? v.rawTool
                  : undefined;
              const serverId =
                typeof v.serverId === "string" && v.serverId
                  ? v.serverId
                  : undefined;
              const serverName =
                typeof v.serverName === "string" && v.serverName
                  ? v.serverName
                  : undefined;
              const callId =
                typeof v.callId === "string" && v.callId
                  ? v.callId
                  : `${toolName || "tool"}-${Date.now()}`;
              const argsText =
                typeof v.args === "string"
                  ? v.args
                  : v.args != null
                    ? JSON.stringify(v.args)
                    : undefined;
              if (toolName) {
                runStore.patchRun(run.id, (r) => ({
                  toolCalls: [
                    ...(r.toolCalls ?? []),
                    {
                      callId,
                      tool: toolName,
                      ...(rawTool ? { rawTool } : {}),
                      ...(serverId ? { serverId } : {}),
                      ...(serverName ? { serverName } : {}),
                      ...(argsText ? { args: argsText } : {}),
                      status: "running",
                      tStart:
                        typeof v.t === "number"
                          ? v.t
                          : Math.round(performance.now() - r.startedAt),
                    },
                  ],
                }));
              }
              runStore.addEvent({
                kind: "data",
                label: toolName
                  ? serverName
                    ? `Running ${serverName} · ${toolName}`
                    : `Running ${toolName}`
                  : "Fetching data",
                detail: argsText ? argsText : toolName,
                tone: "data",
              });
              break;
            }
            case "data:done": {
              const toolName =
                typeof v.tool === "string" && v.tool ? v.tool : "";
              const serverId =
                typeof v.serverId === "string" && v.serverId
                  ? v.serverId
                  : undefined;
              const serverName =
                typeof v.serverName === "string" && v.serverName
                  ? v.serverName
                  : undefined;
              const callId =
                typeof v.callId === "string" && v.callId ? v.callId : "";
              const ok = v.ok !== false;
              const durationMs =
                typeof v.durationMs === "number" ? v.durationMs : undefined;
              const errMsg =
                typeof v.error === "string" && v.error ? v.error : undefined;
              runStore.patchRun(run.id, (r) => {
                const list = [...(r.toolCalls ?? [])];
                let idx = callId
                  ? list.findLastIndex((tc) => tc.callId === callId)
                  : -1;
                if (idx === -1 && toolName) {
                  idx = list.findLastIndex(
                    (tc) => tc.tool === toolName && tc.status === "running",
                  );
                }
                if (idx === -1) {
                  idx = list.findLastIndex((tc) => tc.status === "running");
                }
                if (idx >= 0) {
                  list[idx] = {
                    ...list[idx],
                    status: ok ? "succeeded" : "failed",
                    ...(serverId ? { serverId } : {}),
                    ...(serverName ? { serverName } : {}),
                    ...(durationMs != null ? { durationMs } : {}),
                    ...(errMsg ? { error: errMsg } : {}),
                    tEnd:
                      typeof v.t === "number"
                        ? v.t
                        : Math.round(performance.now() - r.startedAt),
                  };
                }
                return { toolCalls: list };
              });
              const legacySource = String(
                v.source ??
                  (v.sources as string[] | undefined)?.join(", ") ??
                  "",
              );
              const detail = errMsg
                ? errMsg
                : durationMs != null
                  ? `${Math.round(durationMs)} ms`
                  : legacySource;
              runStore.addEvent({
                kind: "data",
                label: toolName
                  ? ok
                    ? `Tool ${toolName} done`
                    : `Tool ${toolName} failed`
                  : "Data ready",
                detail: detail || undefined,
                tone: ok ? "data" : "error",
              });
              break;
            }
            case "user:action": {
              runStore.addAction({
                runId: run.id,
                surfaceId: v.surfaceId ? String(v.surfaceId) : null,
                name: String(v.name ?? "action"),
                sourceComponentId: v.sourceComponentId
                  ? String(v.sourceComponentId)
                  : null,
                context: v.context ?? null,
                payload: v.payload ?? null,
                t: v.t,
              });
              runStore.addEvent({
                kind: "data",
                label: `Action ${String(v.name ?? "userAction")}`,
                detail: v.sourceComponentId
                  ? `#${String(v.sourceComponentId)}`
                  : undefined,
                tone: "data",
                t: v.t,
              });
              break;
            }
            case "attempt:start":
              runStore.patchRun(run.id, (r) => ({
                attemptList: [
                  ...(r.attemptList ?? []),
                  {
                    attempt: Number(v.attempt) || (r.attemptList?.length ?? 0) + 1,
                    format: v.format === "json" ? "json" : "express",
                    isFallback: Boolean(v.isFallback),
                    model: v.model ? String(v.model) : undefined,
                    status: "running",
                    tStart:
                      typeof v.t === "number"
                        ? v.t
                        : Math.round(performance.now() - r.startedAt),
                  },
                ],
              }));
              if (Number(v.attempt) > 1 || v.isFallback) {
                runStore.addEvent({
                  kind: "compose",
                  label: v.isFallback
                    ? "Falling back to A2UI JSON"
                    : `Retry attempt ${Number(v.attempt)}`,
                  detail: v.model ? String(v.model) : undefined,
                  tone: "dynamic",
                  t: v.t,
                });
              }
              break;
            case "compose:start":
              runStore.addEvent({
                kind: "compose",
                label:
                  v.format === "express"
                    ? "Writing A2UI Express"
                    : "Writing A2UI JSON",
                detail: String(v.model),
                tone: "dynamic",
              });
              break;
            case "macro":
              runStore.patchRun(run.id, (r) => ({
                macros: [
                  ...r.macros,
                  {
                    id: String(v.id),
                    macro: String(v.macro),
                    components: Number(v.components),
                    ...(Array.isArray(v.expandedIds)
                      ? { expandedIds: v.expandedIds.map(String) }
                      : {}),
                  },
                ],
              }));
              runStore.addEvent({
                kind: "macro",
                label: `Macro ${v.macro} expanded`,
                detail: `#${v.id} into ${v.components} standard components`,
                tone: "data",
              });
              break;
            case "format:stats":
              runStore.patchRun(run.id, {
                payload: v as unknown as RunRecord["payload"],
              });
              break;
            case "skeleton":
              runStore.addEvent({
                kind: "skeleton",
                label: "Template skeleton",
                detail: `${v.template}: ${v.components} slots known before data`,
                tone: "fixed",
              });
              break;
            case "compose:header":
              runStore.patchRun(run.id, { openId: String(v.id), openChars: 0 });
              runStore.addEvent({
                kind: "frame",
                label: `[ ] ${v.component}`,
                detail: `#${v.id} frame`,
                tone: "muted",
              });
              break;
            case "compose:progress":
              runStore.patchRun(run.id, {
                tps: Number(v.tps) || null,
                tokens: Number(v.tokens) || null,
                openChars: Number(v.chars) || 0,
                openId: v.id ? String(v.id) : null,
              });
              break;
            case "compose:first-token":
              runStore.addEvent({
                kind: "compose",
                label: "First token",
                tone: "muted",
              });
              break;
            case "compose:component":
              runStore.addEvent({
                kind: "op",
                label: `+ ${v.component}`,
                detail: `#${v.id}${Array.isArray(v.repaired) && v.repaired.length ? `, repaired ${(v.repaired as string[]).join(", ")}` : ""}${Array.isArray(v.failed) && v.failed.length ? `, invalid ${(v.failed as string[]).join("; ")}` : ""}`,
                tone:
                  Array.isArray(v.failed) && v.failed.length
                    ? "error"
                    : "muted",
                ...(typeof v.line === "string" ? { line: v.line } : {}),
              });
              if (typeof v.line === "string")
                runStore.addLine({
                  kind: "line",
                  text: v.line,
                  id: String(v.id),
                  component: String(v.component),
                  format: v.format === "json" ? "json" : "express",
                  ...(v.isMacro ? { isMacro: true } : {}),
                });
              break;
            case "compose:line":
              // A statement that is not a component (an Express `$/path = value` data line).
              if (typeof v.line === "string")
                runStore.addLine({
                  kind: "line",
                  text: v.line,
                  format: v.format === "json" ? "json" : "express",
                });
              break;
            case "paint":
              runStore.patchRun(run.id, { serverPaintMs: v.t });
              runStore.addEvent({
                kind: "ops",
                label: v.updated
                  ? "Update emitted"
                  : v.blueprint
                    ? "First frame emitted"
                    : "A2UI ops emitted",
                detail: v.blueprint
                  ? "component id read before its props"
                  : `${v.components} components${v.progressive ? ", streaming" : ""}`,
                tone: "paint",
              });
              break;
            case "geo": {
              const dropped = (v.dropped as string[]) ?? [];
              const unverified = (v.unverified as string[]) ?? [];
              runStore.addEvent({
                kind: "geo",
                label: `Geocoded ${v.component} pins`,
                detail: `${v.geocoded} placed by OpenStreetMap${dropped.length ? `, dropped ${dropped.join(", ")} (whole city, not a stop)` : ""}${unverified.length ? `, not found: ${unverified.join(", ")}` : ""}`,
                tone: "data",
              });
              break;
            }
            case "validate": {
              const errors = Array.isArray(v.errors)
                ? (v.errors as string[])
                : [];
              const rawError =
                typeof v.rawError === "string" ? v.rawError : errors.join("; ");
              runStore.patchRun(run.id, (r) => {
                const list = [...(r.attemptList ?? [])];
                let idx = list.findLastIndex((a) => a.status === "running");
                if (idx === -1 && list.length > 0) idx = list.length - 1;
                if (idx >= 0) {
                  list[idx] = {
                    ...list[idx],
                    status: v.ok ? "succeeded" : "failed",
                    tEnd:
                      typeof v.t === "number"
                        ? v.t
                        : Math.round(performance.now() - r.startedAt),
                    ...(!v.ok && rawError ? { error: rawError } : {}),
                    ...(v.fallbackTo === "json" ? { fallbackTo: "json" } : {}),
                  };
                }
                return { attemptList: list };
              });
              runStore.addEvent({
                kind: "validate",
                label: v.ok ? "Validated" : "Validation issues",
                detail: v.ok
                  ? `${v.components} components`
                  : errors.join("; "),
                tone: v.ok ? "muted" : "error",
              });
              // Express that did not compile is written again, then as JSON: the live view marks where each attempt starts.
              if (v.retry) {
                const toJson =
                  v.fallbackTo === "json" ||
                  errors.some((e) => /as JSON instead/.test(e));
                runStore.addLine({
                  kind: "divider",
                  text: toJson
                    ? "Still did not compile. Writing the surface as JSON instead."
                    : "Did not compile. The model writes it again.",
                });
              }
              break;
            }
            case "spans": {
              const rawSpans = Array.isArray(v.spans) ? v.spans : [];
              const spans = rawSpans
                .filter(
                  (s): s is Record<string, unknown> =>
                    !!s && typeof s === "object",
                )
                .map((s) => ({
                  name: String(s.name ?? ""),
                  count: Number(s.count) || 1,
                  durationMs: Number(s.durationMs) || 0,
                  ...(s.maxMs != null ? { maxMs: Number(s.maxMs) || 0 } : {}),
                  ...(s.errors != null
                    ? { errors: Number(s.errors) || 0 }
                    : {}),
                }))
                .filter((s) => s.name.length > 0);
              const nextTraceId =
                typeof v.traceId === "string" && v.traceId ? v.traceId : null;
              const nextTraceUrl = safeHttpUrl(v.traceUrl);
              runStore.patchRun(run.id, (r) => ({
                spans,
                traceId: nextTraceId ?? r.traceId,
                traceUrl: nextTraceUrl ?? r.traceUrl,
              }));
              break;
            }
            case "error":
              runStore.addEvent({
                kind: "error",
                label: "Error",
                detail: String(v.detail ?? v.message),
                tone: "error",
              });
              // The run can't produce its UI: it ends as failed, with the message the chat shows.
              if (v.failed)
                runStore.patchRun(run.id, (r) => {
                  const list = [...(r.attemptList ?? [])];
                  const idx = list.findLastIndex((a) => a.status === "running");
                  if (idx >= 0) {
                    list[idx] = {
                      ...list[idx],
                      status: "failed",
                      tEnd:
                        typeof v.t === "number"
                          ? v.t
                          : Math.round(performance.now() - r.startedAt),
                      error: String(v.detail ?? v.message),
                    };
                  }
                  return {
                    error: String(v.message),
                    attemptList: list,
                  };
                });
              break;
          }
        }
        if (e.type === "RUN_FINISHED") runStore.endRun(run.id, "done");
        if (e.type === "RUN_ERROR")
          runStore.endRun(
            run.id,
            "error",
            "The model stopped answering. Try again.",
          );
      },
    });
    return () => sub.unsubscribe();
  }, [agent, client, started]);
  return null;
}
