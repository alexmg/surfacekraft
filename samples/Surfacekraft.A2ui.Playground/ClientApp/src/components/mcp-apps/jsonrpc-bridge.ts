import {
  clampReportedHeight,
  createIsolatedSandboxIframe,
  injectIntoHtmlHead,
  validateSafeHttpsUrl,
} from "@/components/sandbox/sandbox-utils";

const THEME_SYNC_TYPE = "__sk_mcp_app_theme";

/** Extracts `--custom-property: value;` declarations from theme CSS for SEP-1865 `hostContext.styles.variables`. */
export function extractCssVariables(css: string, limit = 256): Record<string, string> {
  const variables: Record<string, string> = {};
  const pattern = /(--[a-zA-Z0-9_-]+)\s*:\s*([^;{}]+);/g;
  let match: RegExpExecArray | null;
  let count = 0;
  while ((match = pattern.exec(css)) !== null && count < limit) {
    variables[match[1]] = match[2].trim();
    count++;
  }
  return variables;
}

export interface McpBridgeEvent {
  readonly direction: "guest->host" | "host->guest";
  readonly method: string;
  readonly rpcId?: string | number;
  readonly status?: "ok" | "error" | "pending" | "notification";
  readonly payload?: unknown;
}

export interface PendingToolConfirmation {
  readonly id: string | number;
  readonly toolName: string;
  readonly serverName: string;
  readonly reason: string;
  readonly arguments?: Record<string, unknown>;
  approve: () => Promise<{ ok: boolean; error?: string }>;
  deny: () => void;
}

export type McpAppDisplayMode = "inline" | "fullscreen" | "pip";

export interface McpAppFrameHandle {
  readonly iframe: HTMLIFrameElement;
  pushToolInputPartial(partial: Record<string, unknown>): void;
  pushToolInput(input: Record<string, unknown>): void;
  pushToolResult(result: unknown): void;
  pushToolCancelled(reason?: string): void;
  setDisplayMode(mode: McpAppDisplayMode): void;
  updateTheme(css: string, isDark?: boolean): void;
  destroy(): void;
}

function escapeHtmlAttr(value: string): string {
  return value.replaceAll("&", "&amp;").replaceAll('"', "&quot;").replaceAll("<", "&lt;").replaceAll(">", "&gt;");
}

function buildThemeSyncScript(): string {
  return `<script>
(function () {
  window.addEventListener("message", function (ev) {
    var d = ev.data;
    if (d && d.type === ${JSON.stringify(THEME_SYNC_TYPE)} && typeof d.css === "string") {
      var el = document.getElementById("__sk-theme");
      if (el) el.textContent = d.css;
    }
  });
})();
</script>`;
}

export function buildMcpAppSrcDoc(html: string, csp: string | undefined, themeCss: string): string {
  const cspMeta = csp
    ? `<meta http-equiv="Content-Security-Policy" content="${escapeHtmlAttr(csp)}" />`
    : `<meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data: blob:; font-src data:; connect-src 'none'; frame-src 'none'; object-src 'none'; base-uri 'none'; form-action 'none';" />`;
  const styleTag = `<style id="__sk-theme">${themeCss}</style>`;
  return injectIntoHtmlHead(html, `${cspMeta}\n${styleTag}\n${buildThemeSyncScript()}`);
}

export function createMcpAppFrame(options: {
  container: HTMLElement;
  appId: string;
  serverName: string;
  bridgeBaseUrl: string;
  html: string;
  csp?: string;
  permissions?: readonly string[];
  themeCss: string;
  isDark: boolean;
  displayMode?: McpAppDisplayMode;
  availableDisplayModes?: readonly McpAppDisplayMode[];
  initialToolInput?: Record<string, unknown>;
  initialPartialToolInput?: Record<string, unknown>;
  initialToolResult?: unknown;
  onHeight?: (height: number) => void;
  onDisplayModeChange?: (mode: McpAppDisplayMode) => void;
  onSendMessage?: (text: string) => void;
  onModelContextUpdate?: (summary: string) => void;
  onConfirmationRequest?: (pending: PendingToolConfirmation) => void;
  onBridgeEvent?: (event: McpBridgeEvent) => void;
}): McpAppFrameHandle {
  const {
    container,
    appId,
    serverName,
    bridgeBaseUrl,
    html,
    csp,
    permissions,
    themeCss,
    isDark,
    availableDisplayModes = ["inline", "fullscreen", "pip"],
    onHeight,
    onDisplayModeChange,
    onSendMessage,
    onModelContextUpdate,
    onConfirmationRequest,
    onBridgeEvent,
  } = options;

  const iframe = createIsolatedSandboxIframe(permissions);
  let destroyed = false;
  let initialized = false;
  let latestThemeCss = themeCss;
  let latestIsDark = isDark;
  let latestDisplayMode: McpAppDisplayMode = options.displayMode ?? "inline";
  let latestToolInput: Record<string, unknown> | undefined = options.initialToolInput;
  let latestPartialToolInput: Record<string, unknown> | undefined = options.initialPartialToolInput;
  let latestToolResult: unknown = options.initialToolResult;

  const buildHostContext = () => {
    const rect = container.getBoundingClientRect();
    let timeZone: string | undefined;
    try {
      timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone;
    } catch {
      timeZone = undefined;
    }
    return {
      theme: latestIsDark ? "dark" : "light",
      locale: typeof navigator !== "undefined" ? navigator.language : "en-US",
      ...(timeZone ? { timeZone } : {}),
      displayMode: latestDisplayMode,
      availableDisplayModes: [...availableDisplayModes],
      styles: { variables: extractCssVariables(latestThemeCss) },
      containerDimensions: {
        width: Math.round(rect.width || container.clientWidth || 640),
        height: Math.round(rect.height || container.clientHeight || 260),
      },
    };
  };

  const postToGuest = (payload: unknown) => {
    if (destroyed || !iframe.contentWindow) return;
    iframe.contentWindow.postMessage(payload, "*");
  };

  const replyResult = (id: string | number, result: unknown, method = "response") => {
    onBridgeEvent?.({
      direction: "host->guest",
      method,
      rpcId: id,
      status: "ok",
      payload: result,
    });
    postToGuest({ jsonrpc: "2.0", id, result });
  };

  const replyError = (id: string | number, code: number, message: string, method = "error") => {
    onBridgeEvent?.({
      direction: "host->guest",
      method,
      rpcId: id,
      status: "error",
      payload: { code, message },
    });
    postToGuest({ jsonrpc: "2.0", id, error: { code, message } });
  };

  const flushPendingNotifications = () => {
    if (!initialized || destroyed) return;
    // Re-sync the latest theme CSS after guest script boot so any toggle during load is never dropped.
    postToGuest({ type: THEME_SYNC_TYPE, css: latestThemeCss });
    if (latestPartialToolInput !== undefined && latestToolInput === undefined) {
      onBridgeEvent?.({
        direction: "host->guest",
        method: "ui/notifications/tool-input-partial",
        status: "notification",
        payload: latestPartialToolInput,
      });
      postToGuest({
        jsonrpc: "2.0",
        method: "ui/notifications/tool-input-partial",
        params: { arguments: latestPartialToolInput },
      });
    }
    if (latestToolInput !== undefined) {
      onBridgeEvent?.({
        direction: "host->guest",
        method: "ui/notifications/tool-input",
        status: "notification",
        payload: latestToolInput,
      });
      postToGuest({
        jsonrpc: "2.0",
        method: "ui/notifications/tool-input",
        params: latestToolInput,
      });
    }
    if (latestToolResult !== undefined) {
      onBridgeEvent?.({
        direction: "host->guest",
        method: "ui/notifications/tool-result",
        status: "notification",
        payload: latestToolResult,
      });
      postToGuest({
        jsonrpc: "2.0",
        method: "ui/notifications/tool-result",
        params: latestToolResult,
      });
    }
  };

  const executeHostToolCall = async (
    id: string | number,
    toolName: string,
    args: Record<string, unknown> | undefined,
    confirmed: boolean,
    confirmationToken?: string,
  ): Promise<{ ok: boolean; error?: string }> => {
    try {
      const resp = await fetch(`${bridgeBaseUrl.replace(/\/+$/, "")}/tools/call`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          appId,
          toolName,
          arguments: args ?? {},
          confirmed,
          ...(confirmationToken ? { confirmationToken } : {}),
        }),
      });

      const body = (await resp.json().catch(() => ({}))) as {
        ok?: boolean;
        status?: string;
        result?: unknown;
        reason?: string;
        serverName?: string;
        confirmationToken?: string;
        error?: string;
      };

      if (resp.status === 202 && body.status === "confirmation_required") {
        onBridgeEvent?.({
          direction: "host->guest",
          method: `tools/call (${toolName})`,
          rpcId: id,
          status: "pending",
          payload: {
            status: "confirmation_required",
            serverName: body.serverName ?? serverName,
            reason: body.reason,
            arguments: args ?? {},
          },
        });
        if (!onConfirmationRequest) {
          const msg = body.reason ?? "Tool invocation requires confirmation.";
          replyError(id, -32001, msg, `tools/call (${toolName})`);
          return { ok: false, error: msg };
        }
        onConfirmationRequest({
          id,
          toolName,
          serverName: body.serverName ?? serverName,
          reason: body.reason ?? `Allow '${toolName}' to run on ${serverName}?`,
          arguments: args,
          approve: () => executeHostToolCall(id, toolName, args, true, body.confirmationToken),
          deny: () => {
            replyError(id, -32001, `User declined tool call '${toolName}'.`, `tools/call (${toolName})`);
          },
        });
        return { ok: true };
      }

      if (!resp.ok) {
        const msg = body.error ?? `Tool call failed (HTTP ${resp.status}).`;
        replyError(id, -32000, msg, `tools/call (${toolName})`);
        return { ok: false, error: msg };
      }

      replyResult(id, body.result ?? { content: [], isError: false }, `tools/call (${toolName})`);
      return { ok: true };
    } catch (err) {
      const msg = err instanceof Error ? err.message : "Tool call failed.";
      replyError(id, -32000, msg, `tools/call (${toolName})`);
      return { ok: false, error: msg };
    }
  };

  const executeHostResourceRead = async (id: string | number, uri: string) => {
    try {
      const resp = await fetch(`${bridgeBaseUrl.replace(/\/+$/, "")}/resources/read`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ appId, uri }),
      });

      const body = (await resp.json().catch(() => ({}))) as {
        contents?: unknown[];
        error?: string;
      };

      if (!resp.ok) {
        replyError(id, -32000, body.error ?? `Resource read failed (HTTP ${resp.status}).`, `resources/read (${uri})`);
        return;
      }

      replyResult(id, { contents: body.contents ?? [] }, `resources/read (${uri})`);
    } catch (err) {
      replyError(id, -32000, err instanceof Error ? err.message : "Resource read failed.", `resources/read (${uri})`);
    }
  };

  const onMessage = (event: MessageEvent) => {
    if (destroyed || event.source !== iframe.contentWindow) return;
    const msg = event.data as {
      jsonrpc?: unknown;
      id?: string | number;
      method?: unknown;
      params?: Record<string, unknown>;
    } | null;
    if (!msg || msg.jsonrpc !== "2.0" || typeof msg.method !== "string") return;

    const method = msg.method;
    const params = msg.params ?? {};

    onBridgeEvent?.({
      direction: "guest->host",
      method,
      rpcId: msg.id,
      status: msg.id === undefined ? "notification" : "ok",
      payload: Object.keys(params).length > 0 ? params : undefined,
    });

    if (method === "ui/initialize" && msg.id !== undefined) {
      const hostCapabilities: Record<string, Record<string, never>> = {
        openLinks: {},
        serverTools: {},
        serverResources: {},
      };
      if (onModelContextUpdate) {
        hostCapabilities.updateModelContext = {};
      }
      replyResult(
        msg.id,
        {
          protocolVersion: "2026-01-26",
          hostInfo: { name: "Surfacekraft Playground", version: "1.0.0" },
          hostCapabilities,
          hostContext: buildHostContext(),
        },
        "ui/initialize",
      );
      return;
    }

    if (method === "ui/request-display-mode" && msg.id !== undefined) {
      const requested = typeof params.mode === "string" ? params.mode : "";
      if (requested !== "inline" && requested !== "fullscreen" && requested !== "pip") {
        replyError(msg.id, -32602, "displayMode must be 'inline', 'fullscreen', or 'pip'.", "ui/request-display-mode");
        return;
      }
      const nextMode: McpAppDisplayMode = availableDisplayModes.includes(requested)
        ? requested
        : "inline";
      latestDisplayMode = nextMode;
      onDisplayModeChange?.(nextMode);
      replyResult(msg.id, { mode: nextMode }, "ui/request-display-mode");
      if (initialized && !destroyed) {
        const ctxParams = { displayMode: nextMode };
        onBridgeEvent?.({
          direction: "host->guest",
          method: "ui/notifications/host-context-changed",
          status: "notification",
          payload: ctxParams,
        });
        postToGuest({
          jsonrpc: "2.0",
          method: "ui/notifications/host-context-changed",
          params: ctxParams,
        });
      }
      return;
    }

    if (method === "ui/notifications/initialized") {
      initialized = true;
      flushPendingNotifications();
      return;
    }

    if (method === "ui/notifications/size-changed") {
      const clamped = clampReportedHeight(params.height);
      if (clamped !== null) onHeight?.(clamped);
      return;
    }

    if (method === "ui/open-link" && msg.id !== undefined) {
      const safe = validateSafeHttpsUrl(params.url);
      if (!safe) {
        replyError(msg.id, -32602, "Only https:// URLs are allowed for ui/open-link.");
        return;
      }
      window.open(safe, "_blank", "noopener,noreferrer");
      replyResult(msg.id, {});
      return;
    }

    if (method === "ui/message" && msg.id !== undefined) {
      const content = Array.isArray(params.content) ? params.content : [];
      const textParts = content
        .map((c) => (c && typeof c === "object" && (c as { type?: string }).type === "text" && typeof (c as { text?: string }).text === "string"
          ? (c as { text: string }).text
          : ""))
        .filter(Boolean);
      const combined = textParts.join("\n").trim();
      if (!combined) {
        replyError(msg.id, -32602, "ui/message requires at least one non-empty text block.");
        return;
      }
      onSendMessage?.(combined);
      replyResult(msg.id, {});
      return;
    }

    if (method === "ui/update-model-context" && msg.id !== undefined) {
      if (!onModelContextUpdate) {
        replyError(
          msg.id,
          -32601,
          "Host does not support ui/update-model-context.",
          "ui/update-model-context",
        );
        return;
      }
      const content = Array.isArray(params.content) ? params.content : [];
      const text = content
        .map((c) => (c && typeof c === "object" && typeof (c as { text?: string }).text === "string"
          ? (c as { text: string }).text
          : ""))
        .filter(Boolean)
        .join("\n")
        .slice(0, 4000);
      onModelContextUpdate(text);
      replyResult(msg.id, {}, "ui/update-model-context");
      return;
    }

    if (method === "tools/call" && msg.id !== undefined) {
      const toolName = typeof params.name === "string" ? params.name : "";
      if (!toolName) {
        replyError(msg.id, -32602, "tools/call requires a non-empty 'name'.");
        return;
      }
      const args = params.arguments && typeof params.arguments === "object"
        ? (params.arguments as Record<string, unknown>)
        : undefined;
      void executeHostToolCall(msg.id, toolName, args, false);
      return;
    }

    if (method === "resources/read" && msg.id !== undefined) {
      const uri = typeof params.uri === "string" ? params.uri : "";
      if (!uri) {
        replyError(msg.id, -32602, "resources/read requires a non-empty 'uri'.");
        return;
      }
      void executeHostResourceRead(msg.id, uri);
      return;
    }

    if (msg.id !== undefined) {
      replyError(msg.id, -32601, `Unsupported MCP App method '${method}'.`);
    }
  };

  const onLoad = () => {
    if (!destroyed) {
      postToGuest({ type: THEME_SYNC_TYPE, css: latestThemeCss });
    }
  };

  window.addEventListener("message", onMessage);
  iframe.addEventListener("load", onLoad);
  iframe.srcdoc = buildMcpAppSrcDoc(html, csp, latestThemeCss);
  container.replaceChildren(iframe);

  return {
    iframe,
    pushToolInputPartial(partial: Record<string, unknown>) {
      latestPartialToolInput = partial;
      if (initialized && !destroyed) {
        onBridgeEvent?.({
          direction: "host->guest",
          method: "ui/notifications/tool-input-partial",
          status: "notification",
          payload: partial,
        });
        postToGuest({
          jsonrpc: "2.0",
          method: "ui/notifications/tool-input-partial",
          params: { arguments: partial },
        });
      }
    },
    pushToolInput(input: Record<string, unknown>) {
      latestToolInput = input;
      if (initialized && !destroyed) {
        onBridgeEvent?.({
          direction: "host->guest",
          method: "ui/notifications/tool-input",
          status: "notification",
          payload: input,
        });
        postToGuest({
          jsonrpc: "2.0",
          method: "ui/notifications/tool-input",
          params: input,
        });
      }
    },
    pushToolResult(result: unknown) {
      latestToolResult = result;
      if (initialized && !destroyed) {
        onBridgeEvent?.({
          direction: "host->guest",
          method: "ui/notifications/tool-result",
          status: "notification",
          payload: result,
        });
        postToGuest({
          jsonrpc: "2.0",
          method: "ui/notifications/tool-result",
          params: result,
        });
      }
    },
    pushToolCancelled(reason?: string) {
      if (initialized && !destroyed) {
        const params = reason ? { reason } : {};
        onBridgeEvent?.({
          direction: "host->guest",
          method: "ui/notifications/tool-cancelled",
          status: "notification",
          payload: params,
        });
        postToGuest({
          jsonrpc: "2.0",
          method: "ui/notifications/tool-cancelled",
          params,
        });
      }
    },
    setDisplayMode(mode: McpAppDisplayMode) {
      if (mode === latestDisplayMode) return;
      latestDisplayMode = mode;
      if (initialized && !destroyed) {
        const params = { displayMode: mode };
        onBridgeEvent?.({
          direction: "host->guest",
          method: "ui/notifications/host-context-changed",
          status: "notification",
          payload: params,
        });
        postToGuest({
          jsonrpc: "2.0",
          method: "ui/notifications/host-context-changed",
          params,
        });
      }
    },
    updateTheme(css: string, nextIsDark?: boolean) {
      const darkChanged = nextIsDark !== undefined && nextIsDark !== latestIsDark;
      const cssChanged = css !== latestThemeCss;
      latestThemeCss = css;
      if (nextIsDark !== undefined) {
        latestIsDark = nextIsDark;
      }
      postToGuest({ type: THEME_SYNC_TYPE, css });
      if (initialized && (darkChanged || cssChanged) && !destroyed) {
        const params = {
          theme: latestIsDark ? "dark" : "light",
          styles: { variables: extractCssVariables(latestThemeCss) },
        };
        onBridgeEvent?.({
          direction: "host->guest",
          method: "ui/notifications/host-context-changed",
          status: "notification",
          payload: params,
        });
        postToGuest({
          jsonrpc: "2.0",
          method: "ui/notifications/host-context-changed",
          params,
        });
      }
    },
    destroy() {
      if (destroyed) return;
      if (initialized && iframe.contentWindow) {
        onBridgeEvent?.({
          direction: "host->guest",
          method: "ui/notifications/teardown",
          status: "notification",
        });
        postToGuest({
          jsonrpc: "2.0",
          method: "ui/notifications/teardown",
          params: {},
        });
      }
      destroyed = true;
      window.removeEventListener("message", onMessage);
      iframe.removeEventListener("load", onLoad);
      iframe.remove();
    },
  };
}
