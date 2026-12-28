# Surfacekraft.Abstractions

Shared cross-protocol abstractions for the Surfacekraft .NET Agent SDK (A2UI, Open Intelligent UI, and MCP Apps), with zero ASP.NET Core, MCP, or LLM vendor SDK dependencies.

## Highlights

- `ToolArgsDeltaContent` — `Microsoft.Extensions.AI.AIContent` representing incremental tool-call JSON argument fragments.
- `IToolArgsDeltaExtractor`, `IToolArgsDeltaExtractorFactory`, `CompositeToolArgsDeltaExtractor`, and `ToolArgsDeltaExtractorBuilder` — Native AOT–safe, zero-reflection plugin model for extracting live tool-call argument deltas from any `IChatClient` provider's `ChatResponseUpdate.RawRepresentation`.
- `JsonElementToolArgsDeltaExtractor` — Built-in AOT-safe extractor for raw provider JSON/SSE frames (OpenAI Chat Completions, OpenAI Responses, Anthropic `input_json_delta`, Gemini `functionCall`, and Bedrock `contentBlockDelta`).
- `SurfacekraftDiagnostics` — Unified OpenTelemetry `ActivitySource` and `Meter` constants spanning A2UI, Intelligent UI, and MCP Apps.
