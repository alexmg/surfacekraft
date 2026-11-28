# A2UI.NET

Blah

## Checkout A2UI submodule

The `Update-A2uiSubmodule.ps1` performs these operations in order:

- Initializes the submodule if needed
- Applies the required sparse-checkout patterns
- Updates the submodule to remote (unless you skip)
- Reapplies sparse-checkout

Default behavior (includes remote update):

```powershell
./scripts/Update-A2uiSubmodule.ps1
```

Keep current submodule commit, only enforce sparse-checkout:

```powershell
./scripts/Update-A2uiSubmodule.ps1 -SkipRemoteUpdate
```

Target a different submodule path:

```powershell
./scripts/Update-A2uiSubmodule.ps1 -SubmodulePath A2UI
```

## A2UI.NET Playground

The interactive Playground sample lives in [`samples/A2UI.Playground`](samples/A2UI.Playground) (.NET AG-UI backend + static/proxy host) with its Next.js A2UI 1.0 frontend nested under [`samples/A2UI.Playground/ClientApp`](samples/A2UI.Playground/ClientApp). It includes both the **Playground v1.0** catalog and a switchable **Code Analyzer v1** catalog backed by the [Glider](https://glidermcp.com/) Roslyn MCP server (`dotnet tool exec "glider@*"`, verified automatically during build) for live `.sln`/`.slnx`/`.csproj` static analysis, runtime workspace switching/reloading, and Run-tab tool telemetry:

```powershell
# Aspire dev mode (recommended)
aspire run

# Static mode (build once with pnpm, then run .NET backend alone)
pnpm --dir samples/A2UI.Playground/ClientApp build:static
dotnet run -c Release --project samples/A2UI.Playground/A2UI.Playground.csproj
```

## AG-UI Hosting (`A2UI.Hosting.AGUI`)

[`A2UI.Hosting.AGUI`](src/A2UI.Hosting.AGUI) wraps A2UI 1.0 surface operations in AG-UI `ACTIVITY_SNAPSHOT` and `ACTIVITY_DELTA` events via [`A2uiAguiAgent`](src/A2UI.Hosting.AGUI/A2uiAguiAgent.cs) and [`A2uiSurfaceEmitter`](src/A2UI.Hosting.AGUI/A2uiSurfaceEmitter.cs).

### `OperationsPropertyName`

[`A2uiSurfaceEnvelopeOptions.OperationsPropertyName`](src/A2UI.Hosting.AGUI/A2uiSurfaceEnvelopeOptions.cs) configures the JSON property name on the `a2ui-surface` activity `content` object that holds the array of A2UI operations (default: `"operations"`).

**Why it exists:** Different AG-UI/A2UI frontends use different property names for that array. By default, `A2UI.Hosting.AGUI` and [`A2UI.Hosting.CopilotKit`](src/A2UI.Hosting.CopilotKit) (`generative-ui-surface`) emit `content.operations`, whereas upstream `@ag-ui/a2ui-middleware`, `@ag-ui/a2ui-toolkit`, and `@copilotkit/a2ui-renderer` in `a2ui-surface` mode expect `content.a2ui_operations` (`A2UI_OPERATIONS_KEY`). Making the property name configurable lets `.NET` server hosts interoperate with upstream AG-UI/A2UI clients (or custom envelopes) without client-side payload rewriting.

**What it does:**

- **Initial snapshots (`ACTIVITY_SNAPSHOT`):** `A2uiSurfaceEmitter.CreateSurface` writes the initial `createSurface` operation array under `content[OperationsPropertyName]` (for example, `content.a2ui_operations`).
- **Incremental patches (`ACTIVITY_DELTA`):** `A2uiSurfaceEmitter.UpsertComponents` and `UpdateDataModel` append operations using `FormatOperationsAppendPath()`, emitting an RFC 6901-escaped JSON Pointer path such as `"/a2ui_operations/-"`.
- **Multi-turn history extraction:** `A2uiAguiAgent`, `AguiConversationInspector` (`FindTargetPriorSurface`, `ExtractSurfacesFromHistory`, `ParseActivitySurface`), and `UseCopilotKit()`'s `PriorSurfaceResolver` read from the configured property name when reconstructing prior surfaces from incoming `RunAgentInput` history for in-place follow-up edits.
- **Validation:** `A2uiAguiAgentOptions.Validate()` and `A2uiSurfaceEmitter` require a non-null, non-whitespace property name.

```csharp
var options = new A2uiAguiAgentOptions
{
    Catalog = catalog,
    Envelope = new A2uiSurfaceEnvelopeOptions
    {
        OperationsPropertyName = "a2ui_operations",
    },
};
```

> **Note:** `options.UseCopilotKit(...)` replaces `options.Envelope` with `CopilotKitSurfaceEnvelope.CreateOptions(...)` (which defaults to `"operations"`). If your client expects `a2ui_operations`, set `options.Envelope.OperationsPropertyName = "a2ui_operations"` *after* calling `.UseCopilotKit()`.

## Resources

- [A2UI Website](https://a2ui.org/)
- [A2UI Git Repository](https://github.com/a2ui-project/a2ui)
- [Agent SDK Development Guide](https://github.com/a2ui-project/a2ui/blob/main/agent_sdks/agent_sdk_guide.md)
