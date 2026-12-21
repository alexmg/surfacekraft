# 05 — Custom Macros & Catalog Pruning

Shrink prompt size with `ComponentPruningTransformer` and give the LLM reusable domain components via `MacroDefinition` + `MacroExpander` that expand into standard Basic Catalog primitives on the server.

## What it demonstrates

- Defining `MetricCardMacro` in its own file (`MetricCardMacro.cs`)
- Pruning the v1.0 Basic Catalog to 6 primitives with `ComponentPruningTransformer`
- Synthesizing an inference catalog via `MacroExpander.TransformToInferenceCatalog(...)`
- Wiring `MacroExpander` into `A2uiChatClientOptions` with `EmitRawTextDeltas = true`
- Printing both raw model Express output and expanded Basic Catalog transport JSON

## Run

```powershell
# OpenAI
$env:OPENAI_API_KEY = "sk-..."
dotnet run --project samples/getting-started/05-CustomMacrosAndPruning/05-CustomMacrosAndPruning.csproj

# Local Ollama
$env:OPENAI_ENDPOINT = "http://localhost:11434/v1"
$env:OPENAI_MODEL = "qwen3.5:9b"
dotnet run --project samples/getting-started/05-CustomMacrosAndPruning/05-CustomMacrosAndPruning.csproj
```

Without credentials, the sample still prints the full → pruned → inference component counts and exits cleanly with setup instructions.
