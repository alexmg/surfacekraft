# Interactive Playground & Model Providers

The repository includes an interactive **Surfacekraft Playground** (`samples/Surfacekraft.A2ui.Playground`) that pairs a `.NET 10` 4-rail AG-UI backend (`McpAppAguiBridgeAgent` wrapping `PlaygroundIntelligentUiAgent` across **Text**, **A2UI**, **Open Intelligent UI**, and **MCP Apps**) with a Next.js frontend. It includes live protocol-rail switching (**A2UI** / **Intelligent UI** / **MCP Apps** / **Auto**), a built-in Feature Flag Console MCP App server (`ui://demo/feature-flags.html`) with live `tool-input-partial` streaming (`UseMcpApps`), `styles.variables` and fullscreen/PiP host context, destructive confirmation prompts, `iui:validation` / `iui:widget` Run-tab telemetry, Express DSL / JSON / C# / Bridge inspection tabs, OpenTelemetry trace links, and an optional **Code Analyzer** catalog backed by the Glider Roslyn MCP server.

You can configure one model or multiple concurrent LLM providers using three composable layers—**environment variables / Aspire user secrets**, **`appsettings.json` seeded profiles**, and the **runtime Model Providers drawer** in the Playground UI.

---

## Launching the Playground

### Option 1: .NET Aspire *(Recommended)*

`samples/Surfacekraft.A2ui.AppHost` orchestrates the .NET backend, the Next.js dev server (`pnpm` dependencies install automatically on first launch), and the Aspire OpenTelemetry Dashboard:

```powershell
# Launch with the Aspire CLI
aspire run

# Or run the AppHost directly with dotnet
dotnet run --project samples/Surfacekraft.A2ui.AppHost/Surfacekraft.A2ui.AppHost.csproj
```

If `OPENAI_ENDPOINT`, `OPENAI_MODEL`, and `OPENAI_API_KEY` are not already configured, the Aspire Dashboard prompts for them on startup. Check **Save to user secrets** in the prompt so your API key stays in local user secrets outside source control. Once the `playground` resource passes its health check, the AppHost logs its URL and opens it in your default browser automatically (set `PLAYGROUND_OPEN_BROWSER=false` to disable). The internal `playground-frontend` Next.js URL is kept in the dashboard's **Details** view so only the proxied **A2UI Playground** link appears in the summary table.

To pre-populate AppHost user secrets from the CLI:

```powershell
dotnet user-secrets --project samples/Surfacekraft.A2ui.AppHost set OPENAI_ENDPOINT "https://api.openai.com/v1"
dotnet user-secrets --project samples/Surfacekraft.A2ui.AppHost set OPENAI_MODEL "gpt-4o"
dotnet user-secrets --project samples/Surfacekraft.A2ui.AppHost set OPENAI_API_KEY "<your-api-key>"
```

### Option 2: Standalone .NET Host + Static Frontend

Build the Next.js static export once with `pnpm`, then run `Surfacekraft.A2ui.Playground` standalone (without running Node at runtime):

```powershell
pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp install
pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp build:static
dotnet run -c Release --project samples/Surfacekraft.A2ui.Playground/Surfacekraft.A2ui.Playground.csproj
```

In this mode you can also start with no `OPENAI_*` variables set and add providers interactively from the Playground UI after launch.

---

## How Multi-Provider Configuration Works

The Playground's unified registry (`ModelProviderRegistryService`) merges three configuration layers into a single model picker (`GET /api/models` and `GET /api/providers`):

| Layer | Origin Badge | Where Configured | Editable in UI? |
|---|---|---|---|
| **1. Environment / User Secrets** | `env` | `OPENAI_ENDPOINT`, `OPENAI_MODEL`, `OPENAI_API_KEY`, `OPENAI_API_MODE` | Toggle enabled, change API mode (`chat` / `responses`), set as default |
| **2. Seeded Profiles** | `seeded` | `Providers:Profiles` in `appsettings.json` or `IConfiguration` | Toggle enabled, change API mode (`chat` / `responses`), set as default |
| **3. Runtime User Providers** | `custom` | Playground UI (**Model providers** drawer) or `/api/providers` | Full CRUD (add, edit, delete, test connection, toggle, set default) |

All three layers coexist side by side. When you switch models in the composer dropdown, `ModelProviderRoutingChatClient` routes each AG-UI turn (`RunAgentInput.ForwardedProps.model`) to the matching provider's cached `IChatClient` and API wire mode.

### Default Provider Resolution Order

When a client does not specify a model (or requests `"unconfigured"`), the backend selects the first **available** provider in this precedence order:

1. Interactive default saved in `playground-providers.json` (set via the UI star button or `POST /api/providers/{id}/default`)
2. `PLAYGROUND_DEFAULT_PROVIDER_ID` environment variable or `Providers:DefaultProviderId` in `appsettings.json`
3. First seeded profile with `"IsDefault": true`
4. First available provider in registration order (`env` → `seeded` → `custom`)

---

## Endpoint URLs & Wire Modes (`chat` vs `responses`)

OpenAI's `.NET` SDK appends `/chat/completions` or `/responses` to the configured `OpenAIClientOptions.Endpoint` base URL. **Configure the base API URL rather than the full operation path**:

| Provider | Base Endpoint URL | Recommended `ApiMode` | API Key Behavior |
|---|---|---|---|
| **OpenAI (Chat Completions)** | `https://api.openai.com/v1` | `chat` | Required (`${OPENAI_API_KEY}`) |
| **OpenAI (Responses API)** | `https://api.openai.com/v1` | `responses` | Required (`${OPENAI_API_KEY}`) |
| **Azure AI Foundry** | `https://<resource>.services.ai.azure.com/openai/v1` | `responses` *(or `chat`)* | Required (`${AZURE_OPENAI_API_KEY}`) |
| **OpenRouter** | `https://openrouter.ai/api/v1` | `chat` | Required (`${OPENROUTER_API_KEY}`) |
| **Ollama (Local)** | `http://localhost:11434/v1` | `chat` | Optional on loopback for `seeded`/`custom` profiles |
| **LM Studio / vLLM (Local)** | `http://127.0.0.1:1234/v1` *(or `/v1` port)* | `chat` | Optional on loopback for `seeded`/`custom` profiles |

> [!TIP]
> If you paste a full endpoint path ending in `/responses` or `/chat/completions` (for example, `https://<resource>.services.ai.azure.com/openai/v1/responses`), the Playground automatically normalizes the URL by stripping that trailing segment while preserving any query string parameters (such as `?api-version=...`).

### Choosing `chat` vs `responses`

- **`chat`** *(default)*: Uses `OpenAIClient.GetChatClient(model).AsIChatClient()` targeting `/chat/completions`. Recommended for broadest OpenAI-compatible gateway and local server compatibility (OpenRouter, Ollama, vLLM, LM Studio, LiteLLM).
- **`responses`**: Uses `OpenAIClient.GetResponsesClient().AsIChatClient(model)` targeting `/responses` in **stateless mode** (`StoredOutputEnabled = false` / `store: false`), keeping conversation state in AG-UI message history while unlocking reasoning and agentic models on OpenAI and Azure AI Foundry.

---

## Option A: Environment Variables & User Secrets

For a quick single-model setup (or to populate the `env` slot alongside seeded/custom profiles):

| Variable | Default | Purpose |
|---|---|---|
| `OPENAI_ENDPOINT` | — | Base OpenAI-compatible URL (e.g., `https://api.openai.com/v1`) |
| `OPENAI_MODEL` | — | Model identifier or deployment name (e.g., `gpt-4o`, `gpt-5`) |
| `OPENAI_API_KEY` | — | API key for the `OPENAI_*` slot |
| `OPENAI_API_MODE` | `chat` | Client wire API for the `OPENAI_*` slot: `chat` or `responses` |
| `PLAYGROUND_DEFAULT_PROVIDER_ID` | First available | Override default provider ID when no interactive default is persisted |
| `PLAYGROUND_PROVIDERS_CONFIG_PATH` | OS user config dir | Override location of persisted `playground-providers.json` |

> [!NOTE]
> When using the `OPENAI_*` environment variables (`env` origin), `OPENAI_API_KEY` must be non-empty even for local servers (any non-empty placeholder such as `local` works for Ollama). For `seeded` or `custom` providers pointing to loopback hosts (`localhost`, `127.0.0.1`, `[::1]`), the API key field can be left blank.

---

## Option B: Seeding Shared Profiles in `appsettings.json`

Teams and sample deployments can pre-register multiple named profiles under `Providers:Profiles` in `appsettings.json` (or `appsettings.Development.json`, environment variables, or user secrets). Seeded profiles are read-only in structure, while users can still toggle enablement, switch between `chat` and `responses`, or mark one as default at runtime:

```json
{
  "Providers": {
    "DefaultProviderId": "openai-gpt4o",
    "Profiles": [
      {
        "Id": "openai-gpt4o",
        "Label": "GPT-4o (Chat)",
        "Endpoint": "https://api.openai.com/v1",
        "Model": "gpt-4o",
        "ApiKey": "${OPENAI_API_KEY}",
        "ApiMode": "chat",
        "Note": "api.openai.com",
        "Enabled": true,
        "IsDefault": true
      },
      {
        "Id": "foundry-gpt5",
        "Label": "Azure Foundry GPT-5",
        "Endpoint": "https://<resource>.services.ai.azure.com/openai/v1",
        "Model": "gpt-5",
        "ApiKey": "${AZURE_OPENAI_API_KEY}",
        "ApiMode": "responses",
        "Note": "Azure AI Foundry"
      },
      {
        "Id": "ollama-local",
        "Label": "Qwen 3 (Local)",
        "Endpoint": "http://localhost:11434/v1",
        "Model": "qwen3:14b",
        "ApiMode": "chat",
        "Note": "localhost:11434"
      }
    ]
  }
}
```

### Seeded Profile Schema (`SeededModelProviderOptions`)

| Property | Required | Notes |
|---|---|---|
| `Id` | No | Slug identifier; auto-generated from `Label` or `Model` if omitted (`"unconfigured"` is reserved) |
| `Label` *(or `Name`)* | Yes *(unless `Id` set)* | Display name shown in the composer model picker |
| `Endpoint` | Yes | Base URL or `${ENV_VAR}` expression |
| `Model` | Yes | Model or deployment name sent to the provider |
| `ApiKey` | Non-loopback | Literal key or `${ENV_VAR}` reference; optional on `localhost` / `127.0.0.1` |
| `ApiMode` | No (`"chat"`) | `"chat"` or `"responses"` |
| `Note` | No | Subtitle shown in the model picker (defaults to endpoint host) |
| `Enabled` | No (`true`) | Set `false` to seed a disabled template users can enable later |
| `IsDefault` | No (`false`) | Marks this profile as the default seeded choice |

---

## Option C: Runtime UI Drawer & REST API

Open the **Model providers** drawer in the Playground UI either from **Design → Model providers** or by clicking **Manage providers…** at the bottom of the composer's model dropdown:

- **Quick Presets:** One-click templates for **OpenAI**, **OpenAI Responses**, **Azure Foundry**, **Ollama (local)**, and **OpenRouter** pre-fill endpoints, wire modes, and `${ENV_VAR}` placeholders.
- **Test Connection:** Send a minimal probe (`"Respond with the single word: ok"`) before or after saving to verify credentials, base URL normalization, and `chat` vs `responses` compatibility with latency diagnostics.
- **Secret Expansion & Masking:** Placeholders such as `${OPENROUTER_API_KEY}` or `${AZURE_OPENAI_API_KEY}` expand from the backend process environment at evaluation/request time. Missing environment variables surface as an `unavailable` badge and reason directly in the model dropdown. Saved API keys are masked as `••••` in API responses and preserved across edits unless replaced.
- **Atomic Persistence:** User-added providers, `env`/`seeded` overrides (`Enabled`, `ApiMode`), and the chosen default provider persist atomically to:
  - **Windows:** `%LOCALAPPDATA%\Surfacekraft\playground-providers.json`
  - **Linux / macOS:** `$XDG_CONFIG_HOME/surfacekraft/playground-providers.json` (or `~/.config/surfacekraft/playground-providers.json`)
  - Overridable via `PLAYGROUND_PROVIDERS_CONFIG_PATH` or `Providers:ConfigPath`.

### REST Endpoints

| Method & Route | Purpose |
|---|---|
| `GET /api/models` | List model choices (`id`, `label`, `note`, `available`, `reason`, `apiMode`, `origin`, `isDefault`) and `defaultModel` |
| `GET /api/providers` | Inspect the full provider registry (`configPath`, `defaultProviderId`, masked `providers[]`) |
| `POST /api/providers` | Add a user provider |
| `PUT /api/providers/{id}` | Replace/update a user (`custom`) provider |
| `PATCH /api/providers/{id}` | Toggle `enabled`, switch `apiMode`, or update `note` on any (`env`, `seeded`, `custom`) provider |
| `DELETE /api/providers/{id}` | Delete a user (`custom`) provider |
| `POST /api/providers/{id}/default` | Set the active default provider |
| `POST /api/providers/test` / `POST /api/providers/{id}/test` | Test unsaved draft credentials or an existing saved provider |
