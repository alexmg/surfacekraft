import { HttpAgent } from "@ag-ui/client";
import type { AbstractAgent, RunAgentParameters } from "@ag-ui/client";
import {
  AguiErrorCode,
  HttpStatusError,
} from "./types";
import type {
  ActivityMessageRenderer,
  AguiClientErrorEvent,
  AguiClientSubscriber,
} from "./types";

async function aguiFetch(url: string, init: RequestInit): Promise<Response> {
  const response = await globalThis.fetch(url, init);
  if (response.ok) return response;

  let payload: unknown = undefined;
  try {
    const text = await response.text();
    if (text) {
      try {
        payload = JSON.parse(text);
      } catch {
        payload = { error: text };
      }
    }
  } catch {
    // ignore body read failures
  }
  throw new HttpStatusError(response.status, payload);
}

export class PlaygroundHttpAgent extends HttpAgent {
  constructor(options: { url: string; agentId: string; threadId?: string }) {
    super({
      url: options.url,
      agentId: options.agentId,
      threadId: options.threadId ?? crypto.randomUUID(),
      fetch: aguiFetch,
    });
  }
}

export type AguiClientConfig = {
  runtimeUrl?: string;
  agents?: Record<string, AbstractAgent>;
  properties?: Record<string, unknown>;
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  renderActivityMessages?: ActivityMessageRenderer<any>[];
};

export class AguiClient {
  private agents = new Map<string, AbstractAgent>();
  private subscribers = new Set<AguiClientSubscriber>();
  private agentListeners = new Set<() => void>();
  public runtimeUrl: string | undefined;
  public properties: Record<string, unknown> = {};
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  public renderActivityMessages: ActivityMessageRenderer<any>[] = [];

  constructor(config: AguiClientConfig = {}) {
    this.configure(config);
  }

  configure(config: AguiClientConfig): void {
    const nextUrl = config.runtimeUrl?.replace(/\/+$/, "");
    const urlChanged = nextUrl !== this.runtimeUrl;
    this.runtimeUrl = nextUrl;
    if (config.properties !== undefined) {
      this.properties = config.properties;
    }
    if (config.renderActivityMessages !== undefined) {
      this.renderActivityMessages = config.renderActivityMessages;
    }

    if (config.agents) {
      this.agents.clear();
      for (const [id, agent] of Object.entries(config.agents)) {
        if (!agent.agentId) agent.agentId = id;
        this.agents.set(id, agent);
      }
      this.notifyAgentsChanged();
      return;
    }

    if (this.runtimeUrl && (urlChanged || !this.agents.has("default"))) {
      this.agents.set(
        "default",
        new PlaygroundHttpAgent({
          url: `${this.runtimeUrl}/agent/default/run`,
          agentId: "default",
        }),
      );
      this.notifyAgentsChanged();
    }
  }

  getAgent(agentId = "default"): AbstractAgent | undefined {
    return this.agents.get(agentId);
  }

  subscribe(subscriber: AguiClientSubscriber): { unsubscribe: () => void } {
    this.subscribers.add(subscriber);
    return {
      unsubscribe: () => {
        this.subscribers.delete(subscriber);
      },
    };
  }

  subscribeAgents(listener: () => void): () => void {
    this.agentListeners.add(listener);
    return () => {
      this.agentListeners.delete(listener);
    };
  }

  private notifyAgentsChanged(): void {
    for (const fn of this.agentListeners) fn();
  }

  private emitError(event: AguiClientErrorEvent): void {
    for (const sub of this.subscribers) {
      try {
        sub.onError?.(event);
      } catch {
        // isolate subscriber errors
      }
    }
  }

  async runAgent(params: {
    agent: AbstractAgent;
    forwardedProps?: Record<string, unknown>;
    runId?: string;
    tools?: RunAgentParameters["tools"];
    context?: RunAgentParameters["context"];
  }): Promise<void> {
    const { agent, forwardedProps, runId, tools, context } = params;
    const agentId = agent.agentId ?? "default";

    if (agent.isRunning) {
      this.emitError({
        code: AguiErrorCode.AGENT_THREAD_LOCKED,
        error: new Error("Agent is already running on this thread."),
        context: { agentId, threadId: agent.threadId },
      });
      return;
    }

    const mergedForwarded = {
      ...this.properties,
      ...(forwardedProps ?? {}),
    };

    try {
      await agent.runAgent(
        {
          runId: runId ?? crypto.randomUUID(),
          tools,
          context,
          forwardedProps: mergedForwarded,
        },
        {
          onRunErrorEvent: ({ event }) => {
            this.emitError({
              code: AguiErrorCode.AGENT_RUN_ERROR_EVENT,
              error: event,
              context: { agentId, threadId: agent.threadId },
            });
          },
          onRunFailed: ({ error }) => {
            this.emitError({
              code: AguiErrorCode.AGENT_RUN_FAILED,
              error,
              context: { agentId, threadId: agent.threadId },
            });
          },
        },
      );
    } catch (error) {
      if ((error as { name?: string })?.name === "AbortError") {
        return;
      }
      this.emitError({
        code: AguiErrorCode.AGENT_RUN_FAILED,
        error,
        context: { agentId, threadId: agent.threadId },
      });
    }
  }

  stopAgent(params: { agent: AbstractAgent }): void {
    const { agent } = params;
    const agentId = agent.agentId ?? "default";
    const threadId = agent.threadId;

    try {
      agent.abortRun();
    } catch {
      // ignore local abort failure
    }

    if (this.runtimeUrl && threadId) {
      const url = `${this.runtimeUrl}/agent/${encodeURIComponent(agentId)}/stop/${encodeURIComponent(threadId)}`;
      void globalThis
        .fetch(url, { method: "POST" })
        .catch(() => {
          // best-effort server cancellation
        });
    }
  }
}
