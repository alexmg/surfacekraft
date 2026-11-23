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

## Checkout CopilotKit submodule

The CopilotKit A2UI Playground sample (`samples/agent/a2ui_playground`) uses the unmodified frontend from the `CopilotKit` submodule with a shallow, blob-filtered sparse checkout restricted to `examples/showcases/a2ui-playground/`.

Initialize/update the submodule:

```powershell
./scripts/Update-CopilotKitSubmodule.ps1
```

Keep the pinned commit and only enforce sparse-checkout:

```powershell
./scripts/Update-CopilotKitSubmodule.ps1 -SkipRemoteUpdate
```

## Resources

- [A2UI Website](https://a2ui.org/)
- [A2UI Git Repository](https://github.com/a2ui-project/a2ui)
- [Agent SDK Development Guide](https://github.com/a2ui-project/a2ui/blob/main/agent_sdks/agent_sdk_guide.md)
