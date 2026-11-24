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

The interactive Playground sample lives in [`samples/client/playground`](samples/client/playground) (Next.js A2UI 1.0 frontend) and [`samples/agent/a2ui_playground`](samples/agent/a2ui_playground) (.NET AG-UI backend + static/proxy host):

```powershell
# Aspire dev mode (recommended)
aspire run

# Static mode (build once with pnpm, then run .NET backend alone)
pnpm --dir samples/client/playground build:static
dotnet run -c Release --project samples/agent/a2ui_playground/A2uiPlayground.Sample.csproj
```

## Resources

- [A2UI Website](https://a2ui.org/)
- [A2UI Git Repository](https://github.com/a2ui-project/a2ui)
- [Agent SDK Development Guide](https://github.com/a2ui-project/a2ui/blob/main/agent_sdks/agent_sdk_guide.md)
