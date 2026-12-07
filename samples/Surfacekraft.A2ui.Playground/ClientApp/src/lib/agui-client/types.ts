import type { AbstractAgent, ActivityMessage } from "@ag-ui/client";
import type { ComponentType } from "react";
import type { z } from "zod";

export const AguiErrorCode = {
  AGENT_RUN_FAILED: "AGENT_RUN_FAILED",
  AGENT_RUN_FAILED_EVENT: "AGENT_RUN_FAILED_EVENT",
  AGENT_RUN_ERROR_EVENT: "AGENT_RUN_ERROR_EVENT",
  AGENT_THREAD_LOCKED: "AGENT_THREAD_LOCKED",
} as const;

export type AguiErrorCode = (typeof AguiErrorCode)[keyof typeof AguiErrorCode];

export type AguiClientErrorEvent = {
  code: AguiErrorCode | string;
  error: unknown;
  context?: {
    agentId?: string;
    threadId?: string;
  };
};

export type AguiClientSubscriber = {
  onError?: (event: AguiClientErrorEvent) => void;
};

export type ActivityMessageRenderProps<TContent = Record<string, unknown>> = {
  activityType: string;
  content: TContent;
  message: ActivityMessage;
  agent: AbstractAgent | undefined;
};

export type ActivityMessageRenderer<TContent = Record<string, unknown>> = {
  activityType: string;
  content?: z.ZodType<TContent>;
  render: ComponentType<ActivityMessageRenderProps<TContent>>;
};

export class HttpStatusError extends Error {
  readonly status: number;
  readonly payload: unknown;

  constructor(status: number, payload: unknown, message?: string) {
    super(
      message ??
        (payload &&
        typeof payload === "object" &&
        "error" in payload &&
        typeof (payload as { error?: unknown }).error === "string"
          ? (payload as { error: string }).error
          : `HTTP ${status}`),
    );
    this.name = "HttpStatusError";
    this.status = status;
    this.payload = payload;
  }
}
