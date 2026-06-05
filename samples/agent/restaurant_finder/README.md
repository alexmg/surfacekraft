# Restaurant Finder (.NET + Microsoft Agent Framework)

This sample is a .NET version of the restaurant finder agent and uses:

- **Microsoft Agent Framework** (`Microsoft.Agents.AI`)
- **A2UI .NET SDK** from `agent_sdks/dotnet/A2UI.AgentSdk`

It generates an A2UI-aware system prompt using the SDK (`A2uiSchemaManager`) and exposes a
restaurant lookup tool for the model. The agent runs as an ASP.NET Core Minimal API that
can be paired with the Angular client in `samples/client/angular/projects/maf_restaurant/`.

## Prerequisites

- .NET 8 SDK
- Azure OpenAI access
- Environment variables:
  - `AZURE_OPENAI_ENDPOINT`
  - `AZURE_OPENAI_DEPLOYMENT_NAME` (optional, defaults to `gpt-4o-mini`)

## Run

```powershell
cd samples\agent\maf\restaurant_finder
dotnet run
```

The agent starts on `http://localhost:5000` and exposes a `POST /chat` endpoint.

### Request format

```json
{ "query": "Find me Italian restaurants in New York", "contextId": "optional-session-id" }
```

or, for UI events:

```json
{ "event": { "kind": "...", ... }, "contextId": "optional-session-id" }
```

### Response format

```json
{
  "parts": [
    { "kind": "text", "text": "Here are some options..." },
    { "kind": "data", "data": [ { "kind": "updateDataModel", ... } ], "metadata": { "mimeType": "application/a2ui+json" } }
  ],
  "contextId": "session-id"
}
```

## Angular client

See `samples/client/angular/projects/maf_restaurant/` for a matching Angular SSR front-end.

## Notes

- Restaurant data is loaded from `restaurant_data.json`.
- The sample attempts to parse `<a2ui-json>...</a2ui-json>` blocks from responses and prints parsed A2UI JSON when present.
