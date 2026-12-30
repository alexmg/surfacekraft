import { describe, it } from "node:test";
import assert from "node:assert/strict";
import { createMcpAppFrame, type McpBridgeEvent } from "./jsonrpc-bridge";

type MessageListener = (event: { source: unknown; data: unknown }) => void;

function createDomHarness() {
  const postedToGuest: unknown[] = [];
  const windowListeners = new Set<MessageListener>();
  const iframeListeners = new Map<string, Set<() => void>>();

  const contentWindow = {
    postMessage(payload: unknown) {
      postedToGuest.push(payload);
    },
  };

  const iframe = {
    srcdoc: "",
    contentWindow,
    style: {} as Record<string, string>,
    attributes: new Map<string, string>(),
    setAttribute(name: string, value: string) {
      this.attributes.set(name, value);
    },
    addEventListener(type: string, listener: () => void) {
      let set = iframeListeners.get(type);
      if (!set) {
        set = new Set();
        iframeListeners.set(type, set);
      }
      set.add(listener);
    },
    removeEventListener(type: string, listener: () => void) {
      iframeListeners.get(type)?.delete(listener);
    },
    remove() {
      // no-op in harness
    },
  };

  const prevWindow = globalThis.window;
  const prevDocument = globalThis.document;

  Object.defineProperty(globalThis, "window", {
    configurable: true,
    value: {
      addEventListener(type: string, listener: MessageListener) {
        if (type === "message") windowListeners.add(listener);
      },
      removeEventListener(type: string, listener: MessageListener) {
        if (type === "message") windowListeners.delete(listener);
      },
    },
  });

  Object.defineProperty(globalThis, "document", {
    configurable: true,
    value: {
      createElement(tag: string) {
        assert.equal(tag, "iframe");
        return iframe;
      },
    },
  });

  const container = {
    clientWidth: 640,
    clientHeight: 260,
    getBoundingClientRect() {
      return { width: 640, height: 260 };
    },
    replaceChildren() {
      // no-op in harness
    },
  } as unknown as HTMLElement;

  const sendFromGuest = (data: unknown) => {
    for (const listener of [...windowListeners]) {
      listener({ source: contentWindow, data });
    }
  };

  const restore = () => {
    Object.defineProperty(globalThis, "window", { configurable: true, value: prevWindow });
    Object.defineProperty(globalThis, "document", { configurable: true, value: prevDocument });
  };

  return { container, postedToGuest, sendFromGuest, restore };
}

const SURFACEKRAFT_LIGHT_CSS = `:root {
  color-scheme: light;
  --color-accent: #2563eb;
  --border-radius-md: 8px;
}`;

const MATERIAL_LIGHT_CSS = `:root {
  color-scheme: light;
  --color-accent: #6750a4;
  --border-radius-md: 12px;
}`;

describe("createMcpAppFrame updateTheme", () => {
  it("emits host-context-changed when CSS tokens change without a light/dark toggle", () => {
    const harness = createDomHarness();
    const events: McpBridgeEvent[] = [];
    try {
      const frame = createMcpAppFrame({
        container: harness.container,
        appId: "app-1",
        serverName: "test-server",
        bridgeBaseUrl: "/api/mcp-apps",
        html: "<!doctype html><html><head></head><body></body></html>",
        themeCss: SURFACEKRAFT_LIGHT_CSS,
        isDark: false,
        onBridgeEvent: (ev) => events.push(ev),
      });

      harness.sendFromGuest({ jsonrpc: "2.0", id: 1, method: "ui/initialize" });
      harness.sendFromGuest({ jsonrpc: "2.0", method: "ui/notifications/initialized" });
      harness.postedToGuest.length = 0;
      events.length = 0;

      frame.updateTheme(MATERIAL_LIGHT_CSS, false);

      assert.deepEqual(harness.postedToGuest[0], {
        type: "__sk_mcp_app_theme",
        css: MATERIAL_LIGHT_CSS,
      });
      assert.deepEqual(harness.postedToGuest[1], {
        jsonrpc: "2.0",
        method: "ui/notifications/host-context-changed",
        params: {
          theme: "light",
          styles: {
            variables: {
              "--color-accent": "#6750a4",
              "--border-radius-md": "12px",
            },
          },
        },
      });
      assert.equal(events.length, 1);
      assert.equal(events[0].direction, "host->guest");
      assert.equal(events[0].method, "ui/notifications/host-context-changed");
      assert.equal(events[0].status, "notification");

      // Redundant call with identical CSS and isDark does not emit another notification.
      harness.postedToGuest.length = 0;
      events.length = 0;
      frame.updateTheme(MATERIAL_LIGHT_CSS, false);
      assert.equal(harness.postedToGuest.length, 1);
      assert.deepEqual(harness.postedToGuest[0], {
        type: "__sk_mcp_app_theme",
        css: MATERIAL_LIGHT_CSS,
      });
      assert.equal(events.length, 0);

      frame.destroy();
    } finally {
      harness.restore();
    }
  });

  it("emits host-context-changed when light/dark changes even if CSS stays identical (e.g. BYOC)", () => {
    const harness = createDomHarness();
    try {
      const frame = createMcpAppFrame({
        container: harness.container,
        appId: "app-2",
        serverName: "test-server",
        bridgeBaseUrl: "/api/mcp-apps",
        html: "<!doctype html><html><head></head><body></body></html>",
        themeCss: SURFACEKRAFT_LIGHT_CSS,
        isDark: false,
      });

      harness.sendFromGuest({ jsonrpc: "2.0", id: 1, method: "ui/initialize" });
      harness.sendFromGuest({ jsonrpc: "2.0", method: "ui/notifications/initialized" });
      harness.postedToGuest.length = 0;

      frame.updateTheme(SURFACEKRAFT_LIGHT_CSS, true);

      assert.equal(harness.postedToGuest.length, 2);
      assert.deepEqual(harness.postedToGuest[1], {
        jsonrpc: "2.0",
        method: "ui/notifications/host-context-changed",
        params: {
          theme: "dark",
          styles: {
            variables: {
              "--color-accent": "#2563eb",
              "--border-radius-md": "8px",
            },
          },
        },
      });

      frame.destroy();
    } finally {
      harness.restore();
    }
  });

  it("defers host-context-changed before initialization and returns updated variables on ui/initialize", () => {
    const harness = createDomHarness();
    try {
      const frame = createMcpAppFrame({
        container: harness.container,
        appId: "app-3",
        serverName: "test-server",
        bridgeBaseUrl: "/api/mcp-apps",
        html: "<!doctype html><html><head></head><body></body></html>",
        themeCss: SURFACEKRAFT_LIGHT_CSS,
        isDark: false,
      });

      frame.updateTheme(MATERIAL_LIGHT_CSS, false);
      assert.equal(
        harness.postedToGuest.some(
          (m) =>
            typeof m === "object" &&
            m !== null &&
            (m as { method?: string }).method === "ui/notifications/host-context-changed",
        ),
        false,
      );

      harness.sendFromGuest({ jsonrpc: "2.0", id: 1, method: "ui/initialize" });
      const initReply = harness.postedToGuest.find(
        (m) => typeof m === "object" && m !== null && (m as { id?: number }).id === 1,
      ) as { result: { hostContext: { styles: { variables: Record<string, string> } } } };

      assert.deepEqual(initReply.result.hostContext.styles.variables, {
        "--color-accent": "#6750a4",
        "--border-radius-md": "12px",
      });

      frame.destroy();
    } finally {
      harness.restore();
    }
  });
});
