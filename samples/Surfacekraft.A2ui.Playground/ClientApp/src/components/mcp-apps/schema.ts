import { z } from "zod";

export const MCP_APP_ACTIVITY_TYPE = "mcp-app";

export const McpAppContentSchema = z.object({
  appId: z.string(),
  serverId: z.string(),
  serverName: z.string().optional(),
  toolName: z.string(),
  resourceUri: z.string(),
  mimeType: z.string().optional(),
  csp: z.string().optional(),
  permissions: z.array(z.string()).optional(),
  prefersBorder: z.boolean().optional(),
  toolInput: z.record(z.string(), z.unknown()).optional(),
  partialToolInput: z.record(z.string(), z.unknown()).optional(),
  partialToolInputJson: z.string().optional(),
  toolResult: z.unknown().optional(),
  status: z.enum(["streaming_input", "loading", "ready", "error", "cancelled"]).optional(),
  isError: z.boolean().optional(),
  error: z.string().optional(),
  html: z.string().optional(),
  resourcePending: z.boolean().optional(),
  resourceUrl: z.string().optional(),
  bridgeBaseUrl: z.string().optional(),
});

export type McpAppContent = z.infer<typeof McpAppContentSchema>;
