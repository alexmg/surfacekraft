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

## Resources

- [A2UI Website](https://a2ui.org/)
- [A2UI Git Repository](https://github.com/a2ui-project/a2ui)
- [Agent SDK Development Guide](https://github.com/a2ui-project/a2ui/blob/main/agent_sdks/agent_sdk_guide.md)
