"use client";

import {
  createContext,
  createElement,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
} from "react";
import type { ReactNode } from "react";
import type { AbstractAgent, ActivityMessage } from "@ag-ui/client";
import { AguiClient } from "./client";
import type { ActivityMessageRenderer } from "./types";

const AguiClientContext = createContext<AguiClient | null>(null);
const ThreadIdContext = createContext<string | undefined>(undefined);

export function A2uiThreadProvider({
  threadId,
  children,
}: {
  threadId?: string;
  children: ReactNode;
}) {
  return (
    <ThreadIdContext.Provider value={threadId}>
      {children}
    </ThreadIdContext.Provider>
  );
}

export function useA2uiThreadId(): string | undefined {
  return useContext(ThreadIdContext);
}

export function AguiProvider({
  runtimeUrl,
  agents,
  properties,
  renderActivityMessages,
  children,
}: {
  runtimeUrl?: string;
  agents?: Record<string, AbstractAgent>;
  properties?: Record<string, unknown>;
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  renderActivityMessages?: ActivityMessageRenderer<any>[];
  children: ReactNode;
}) {
  const clientRef = useRef<AguiClient | null>(null);
  if (!clientRef.current) {
    clientRef.current = new AguiClient({
      runtimeUrl,
      agents,
      properties,
      renderActivityMessages,
    });
  }
  const client = clientRef.current;

  // Keep properties and renderers synchronously current across renders.
  client.configure({
    runtimeUrl,
    agents,
    properties,
    renderActivityMessages,
  });

  return (
    <AguiClientContext.Provider value={client}>
      {children}
    </AguiClientContext.Provider>
  );
}

export function useOptionalAguiClient(): AguiClient | null {
  return useContext(AguiClientContext);
}

export function useAguiClient(): { client: AguiClient } {
  const client = useContext(AguiClientContext);
  if (!client) {
    throw new Error("useAguiClient must be used inside <AguiProvider>");
  }
  return { client };
}

export function useAgent(options: {
  agentId?: string;
  updates?: readonly string[];
} = {}): { agent: AbstractAgent | undefined; isReady: boolean } {
  const client = useContext(AguiClientContext);
  const agentId = options.agentId ?? "default";
  const updates = options.updates;
  const [, setTick] = useState(0);

  const agent = client?.getAgent(agentId);

  useEffect(() => {
    if (!client) return;
    return client.subscribeAgents(() => setTick((t) => t + 1));
  }, [client]);

  useEffect(() => {
    if (!agent || (Array.isArray(updates) && updates.length === 0)) return;
    const bump = () => setTick((t) => t + 1);
    const sub = agent.subscribe({
      onMessagesChanged: bump,
      onStateChanged: bump,
      onRunInitialized: bump,
      onRunFinalized: bump,
      onRunFailed: bump,
    });
    return () => sub.unsubscribe();
  }, [agent, updates]);

  return useMemo(
    () => ({ agent, isReady: Boolean(agent) }),
    [agent],
  );
}

export function useRenderActivityMessage() {
  const client = useContext(AguiClientContext);
  const agent = client?.getAgent("default");

  const renderActivityMessage = useCallback(
    (message: ActivityMessage): ReactNode => {
      if (!client) return null;
      const renderer = client.renderActivityMessages.find(
        (r) => r.activityType === message.activityType,
      );
      if (!renderer) return null;
      return createElement(renderer.render, {
        activityType: message.activityType,
        content: (message.content ?? {}) as Record<string, unknown>,
        message,
        agent,
      });
    },
    [client, agent],
  );

  return { renderActivityMessage };
}
