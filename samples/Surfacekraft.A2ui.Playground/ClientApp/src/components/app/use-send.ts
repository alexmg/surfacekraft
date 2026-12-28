"use client";

import { useCallback } from "react";
import { useAgent, useAguiClient } from "@/lib/agui-client";
import { runStore } from "@/lib/run-store";
import { useMode } from "./providers";
import type { Mode } from "./providers";

/**
 * Send a prompt through the same agent the chat uses. Surface clicks need no
 * helper: `A2uiSurfaceView` forwards an `event` binding to the agent itself as
 * a user message plus the A2UI 1.0 action in `forwardedProps.a2ui`.
 *
 * `mode` overrides the mode bar for this one prompt (macro suggestions always
 * compose). A failed run never throws: the agent tap marks it, and the chat
 * shows it with a Retry button.
 */
export function useSend() {
  const { agent } = useAgent({ agentId: "default" });
  const { client } = useAguiClient();
  const { mode: current, rail, model, format, validationMode, activeCatalogUri } =
    useMode();

  const send = useCallback(
    async (
      text: string,
      options: { mode?: Mode; forwardedProps?: Record<string, unknown> } = {},
    ) => {
      // The runtime's agent, not a provisional one from before it connected: messages added to that one vanish.
      const live = client.getAgent("default") ?? agent;
      if (!live || live.isRunning) return;
      const mode = options.mode ?? current;
      const messageId = crypto.randomUUID();
      runStore.startRun(text, mode, {
        rail,
        model,
        format,
        validationMode,
        catalogId: activeCatalogUri,
        messageId,
      });
      live.addMessage({ id: messageId, role: "user", content: text });
      await client.runAgent({
        agent: live,
        forwardedProps: {
          mode,
          rail,
          model,
          format,
          validationMode,
          strict: validationMode === "strict",
          catalogId: activeCatalogUri,
          ...options.forwardedProps,
        },
      });
    },
    [agent, client, current, rail, model, format, validationMode, activeCatalogUri],
  );

  return { send, running: !!agent?.isRunning };
}
