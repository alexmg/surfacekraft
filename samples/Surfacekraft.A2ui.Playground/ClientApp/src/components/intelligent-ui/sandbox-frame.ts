import {
  SANDBOX_PREVIEW_UPDATE_TYPE,
  SANDBOX_READY_TYPE,
  SANDBOX_RESIZE_TYPE,
  SANDBOX_RPC_CALL_TYPE,
  SANDBOX_RPC_RESULT_TYPE,
  SANDBOX_RUN_RESULT_TYPE,
  SANDBOX_RUN_TYPE,
  SANDBOX_THEME_TYPE,
} from "./frame-content";
import {
  clampReportedHeight,
  createIsolatedSandboxIframe,
} from "@/components/sandbox/sandbox-utils";

export { clampReportedHeight };

export type SandboxRemoteApi = Record<string, (args: unknown) => Promise<unknown> | unknown>;

export interface SandboxFrameHandle {
  readonly iframe: HTMLIFrameElement;
  readonly ready: Promise<void>;
  run(code: string): Promise<void>;
  updateTheme(css: string): void;
  updatePreview(css: string, bodyHtml: string): void;
  destroy(): void;
}

/**
 * Creates an isolated `<iframe sandbox="allow-scripts">` (no `allow-same-origin`)
 * with nonce-authenticated `postMessage` channels for resizing, live theme CSS updates,
 * sequential script execution, and validated `Websandbox.connection.remote.*` host callbacks.
 */
export function createSandboxFrame(options: {
  container: HTMLElement;
  srcDoc: string;
  nonce: string;
  remoteApi: SandboxRemoteApi;
  onHeight?: (height: number) => void;
  onScriptError?: (message: string) => void;
}): SandboxFrameHandle {
  const { container, srcDoc, nonce, remoteApi, onHeight, onScriptError } = options;

  const iframe = createIsolatedSandboxIframe();

  let destroyed = false;
  let readyResolved = false;
  let latestThemeCss: string | null = null;
  let resolveReady!: () => void;
  const ready = new Promise<void>((resolve) => {
    resolveReady = resolve;
  });

  let runSeq = 0;
  const pendingRuns = new Map<string, () => void>();

  const onMessage = (event: MessageEvent) => {
    if (destroyed || event.source !== iframe.contentWindow) return;
    const data = event.data as Record<string, unknown> | null;
    if (!data || data.nonce !== nonce) return;

    if (data.type === SANDBOX_READY_TYPE) {
      if (latestThemeCss !== null) {
        iframe.contentWindow?.postMessage(
          { type: SANDBOX_THEME_TYPE, nonce, css: latestThemeCss },
          "*",
        );
      }
      if (!readyResolved) {
        readyResolved = true;
        resolveReady();
      }
      return;
    }

    if (data.type === SANDBOX_RESIZE_TYPE) {
      const clamped = clampReportedHeight(data.height);
      if (clamped !== null) onHeight?.(clamped);
      return;
    }

    if (data.type === SANDBOX_RUN_RESULT_TYPE) {
      const id = typeof data.id === "string" ? data.id : "";
      if (data.ok === false && typeof data.error === "string") {
        onScriptError?.(data.error);
      }
      const done = pendingRuns.get(id);
      if (done) {
        pendingRuns.delete(id);
        done();
      }
      return;
    }

    if (data.type === SANDBOX_RPC_CALL_TYPE) {
      const id = typeof data.id === "string" ? data.id : "";
      const name = typeof data.name === "string" ? data.name : "";
      const handler = Object.prototype.hasOwnProperty.call(remoteApi, name)
        ? remoteApi[name]
        : undefined;

      if (!handler) {
        iframe.contentWindow?.postMessage(
          {
            type: SANDBOX_RPC_RESULT_TYPE,
            nonce,
            id,
            error: `Unknown sandbox function '${name}'.`,
          },
          "*",
        );
        return;
      }

      void Promise.resolve()
        .then(() => handler(data.args))
        .then(
          (result) => {
            if (destroyed) return;
            iframe.contentWindow?.postMessage(
              { type: SANDBOX_RPC_RESULT_TYPE, nonce, id, result },
              "*",
            );
          },
          (err: unknown) => {
            if (destroyed) return;
            const message = err instanceof Error ? err.message : String(err);
            iframe.contentWindow?.postMessage(
              { type: SANDBOX_RPC_RESULT_TYPE, nonce, id, error: message },
              "*",
            );
          },
        );
    }
  };

  window.addEventListener("message", onMessage);
  iframe.srcdoc = srcDoc;
  container.appendChild(iframe);

  return {
    iframe,
    ready,
    run(code: string): Promise<void> {
      if (destroyed || !code.trim()) return Promise.resolve();
      const id = `run-${++runSeq}`;
      return new Promise<void>((resolve) => {
        pendingRuns.set(id, resolve);
        iframe.contentWindow?.postMessage(
          { type: SANDBOX_RUN_TYPE, nonce, id, code },
          "*",
        );
      });
    },
    updateTheme(css: string) {
      if (destroyed) return;
      latestThemeCss = css;
      iframe.contentWindow?.postMessage(
        { type: SANDBOX_THEME_TYPE, nonce, css },
        "*",
      );
    },
    updatePreview(css: string, bodyHtml: string) {
      if (destroyed) return;
      iframe.contentWindow?.postMessage(
        { type: SANDBOX_PREVIEW_UPDATE_TYPE, nonce, css, bodyHtml },
        "*",
      );
    },
    destroy() {
      if (destroyed) return;
      destroyed = true;
      window.removeEventListener("message", onMessage);
      for (const resolve of pendingRuns.values()) resolve();
      pendingRuns.clear();
      iframe.remove();
    },
  };
}
