# 04 — Chat Client Middleware (`IChatClient` + `UseA2ui`)

Wrap any OpenAI-compatible `IChatClient` with `.UseA2ui(...)` to get automatic prompt injection, streaming compilation, bounded retries, and Express → DirectJson fallback.

## What it demonstrates

- Configuring `A2uiChatClientOptions` with `DefaultFormat = A2uiInferenceFormat.Express`, `MaxCompileRetries = 1`, and `EnableExpressToDirectJsonFallback = true`
- Streaming `TextContent`, `A2uiLifecycleContent`, `A2uiMessagesContent`, and `A2uiResultContent` from `GetStreamingResponseAsync(...)`
- Gracefully printing setup instructions (including Ollama) when `OPENAI_API_KEY` and `OPENAI_ENDPOINT` are unset

## Run

```powershell
# OpenAI
$env:OPENAI_API_KEY = "sk-..."
dotnet run --project samples/getting-started/04-ChatClientMiddleware/04-ChatClientMiddleware.csproj

# Local Ollama
$env:OPENAI_ENDPOINT = "http://localhost:11434/v1"
$env:OPENAI_MODEL = "qwen3.5:9b"
dotnet run --project samples/getting-started/04-ChatClientMiddleware/04-ChatClientMiddleware.csproj
```

| Environment Variable | Default | Description |
| --- | --- | --- |
| `OPENAI_API_KEY` | *(required unless `OPENAI_ENDPOINT` is set)* | API key for OpenAI or compatible provider |
| `OPENAI_ENDPOINT` | OpenAI default | Custom OpenAI-compatible base URL (e.g. Ollama `http://localhost:11434/v1`) |
| `OPENAI_MODEL` | `gpt-6-luna` | Chat completion model name |
