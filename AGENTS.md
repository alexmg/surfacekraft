# AGENTS.md

## Worktree Setup & A2UI Submodule

Surfacekraft consumes upstream A2UI JSON schemas, catalogs, and conformance fixtures from the `A2UI/` submodule via sparse checkout.

When creating a new git worktree or working in a fresh checkout where `A2UI/` is empty, initialize the submodule at the pinned commit using the repository script:

```powershell
# Initialize the A2UI submodule at the pinned commit and apply sparse-checkout patterns
./scripts/Update-A2uiSubmodule.ps1 -SkipRemoteUpdate
```

- Always pass `-SkipRemoteUpdate` during routine setup so the worktree stays on the pinned submodule commit and applies sparse checkout (`/conformance/**`, `/specification/**`, `/catalogs/**`, `/blueprints/**`, `/python/**`, and `/typescript/agents/**`).
- Avoid running a full `git submodule update --init --recursive` or updating the submodule remote unless you are intentionally synchronizing upstream A2UI changes.

See [CONTRIBUTING.md](CONTRIBUTING.md) for prerequisites, build/test/pack commands, codebase conventions, and commit message guidelines.
