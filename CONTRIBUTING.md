# Contributing to Surfacekraft

Contributions to **Surfacekraft** are welcome under the [Apache-2.0 License](LICENSE). This guide covers prerequisites, repository setup, build/test/pack commands, codebase conventions, and commit formatting.

## Prerequisites

- **[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)** (`10.0.404` or newer feature band, per [global.json](global.json))
- **[PowerShell (`pwsh`)](https://learn.microsoft.com/powershell/)** for repository scripts under `scripts/`
- **Git** with submodule support
- **Node.js `>= 22` and [`pnpm`](https://pnpm.io/) (`10.x`)** *(optional — required when working on the Playground frontend in [`samples/Surfacekraft.A2ui.Playground/ClientApp`](samples/Surfacekraft.A2ui.Playground/ClientApp) or the documentation site in [`site/`](site))*
- **.NET Aspire CLI** *(optional — for running the full Playground + Aspire dashboard stack with `aspire run`)*

## Repository Setup & A2UI Submodule

Surfacekraft consumes upstream A2UI JSON schemas, catalogs, and conformance fixtures from the `A2UI/` submodule via sparse checkout.

```powershell
# Initialize the A2UI submodule at the pinned commit and apply sparse-checkout patterns
./scripts/Update-A2uiSubmodule.ps1 -SkipRemoteUpdate

# Or initialize and update the submodule to the latest remote-tracked upstream commit
./scripts/Update-A2uiSubmodule.ps1
```

[`Update-A2uiSubmodule.ps1`](scripts/Update-A2uiSubmodule.ps1) configures sparse checkout for `/conformance/**`, `/specification/**`, `/catalogs/**`, `/blueprints/**`, `/python/**`, and `/typescript/agents/**`.

## Build, Test & Pack

Run the full solution build, test suites, NuGet packaging, and package verification locally from the repository root:

```powershell
dotnet restore Surfacekraft.slnx
dotnet build Surfacekraft.slnx -c Release --no-restore
dotnet test Surfacekraft.slnx -c Release --no-build
dotnet pack Surfacekraft.slnx -c Release --no-build -o ./artifacts/packages
./scripts/Verify-NuGetPackages.ps1 -PackagesDirectory ./artifacts/packages
```

> [!NOTE]
> Building `Surfacekraft.A2ui.Playground` executes `dotnet tool exec "glider@*"` on clean builds to verify the Glider Roslyn MCP server. Pass `-p:VerifyGliderTool=false` if you are building offline or want to skip that check.

### Playground Frontend & Documentation Site

```powershell
# Run backend + Next.js HMR dev server + Aspire dashboard together
aspire run

# Or build the static frontend export and run the .NET Playground host directly
pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp install
pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp typecheck
pnpm --dir samples/Surfacekraft.A2ui.Playground/ClientApp build:static
dotnet run -c Release --project samples/Surfacekraft.A2ui.Playground/Surfacekraft.A2ui.Playground.csproj

# Optional: build or preview the Astro/Starlight docs site
pnpm --dir site install
pnpm --dir site dev
```

## Codebase Conventions (`CodebaseConventionTests`)

[`CodebaseConventionTests`](tests/Surfacekraft.A2ui.SourceGenerator.Tests/CodebaseConventionTests.cs) enforces repository-wide C# organization rules across `src/`, `samples/`, and `tests/` (excluding `bin/`, `obj/`, `ClientApp/`, `*.g.cs`, and `*.AssemblyInfo.cs`):

1. **One top-level type per file:** Every C# source file must declare at most one top-level type (`class`, `struct`, `record`, `interface`, `enum`, or `delegate`).
2. **Matching file and type names:** Every C# source file declaring a top-level type must be named identically to that type (`<TypeName>.cs`).
3. **Folder-aligned file-scoped namespaces:** Every C# file must declare a single file-scoped namespace matching `<RootNamespace>.<SubFolderPath>` relative to its owning `.csproj`. Only top-level `Program.cs` entry points may omit a namespace declaration. Folders intentionally flattened for public API ergonomics must be registered in `ConsumerFlattenedFolderNamespaces` in [`CodebaseConventionTests.cs`](tests/Surfacekraft.A2ui.SourceGenerator.Tests/CodebaseConventionTests.cs).
4. **Strict library compilation:** Packable projects under `src/` enforce `TreatWarningsAsErrors`, XML documentation generation (`GenerateDocumentationFile`), trimming compatibility (`IsTrimmable`), and Native AOT compatibility (`IsAotCompatible`). Follow formatting rules in [`.editorconfig`](.editorconfig).

## Commit Messages & Releases

This repository uses **[Conventional Commits](https://www.conventionalcommits.org/)** so [`release-please`](https://github.com/googleapis/release-please) can automatically maintain [`CHANGELOG.md`](CHANGELOG.md), bump `<Version>` in [`src/Directory.Build.props`](src/Directory.Build.props), create `v*` git tags, and publish GitHub Releases.

Common commit prefixes:

- `feat:` — new feature or capability
- `fix:` — bug fix
- `docs:` — documentation changes
- `test:` — test additions or fixes
- `refactor:` — code restructuring without behavior change
- `build:` / `ci:` / `chore:` — build configuration, workflows, and maintenance
- Append `!` after the type/scope (e.g., `feat!:`) or include a `BREAKING CHANGE:` footer for breaking API/protocol changes.

## Pull Request Checklist

- Ensure `dotnet test Surfacekraft.slnx -c Release` passes, including [`CodebaseConventionTests`](tests/Surfacekraft.A2ui.SourceGenerator.Tests/CodebaseConventionTests.cs).
- If you modified `.csproj`, `.props`, or packaging assets, run `dotnet pack` and `./scripts/Verify-NuGetPackages.ps1`.
- Update relevant documentation under [`docs/`](docs/README.md) when adding or changing public APIs or host options.