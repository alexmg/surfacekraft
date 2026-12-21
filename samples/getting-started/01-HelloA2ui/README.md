# 01 — Hello A2UI (Offline Parse & Stream)

The smallest possible Surfacekraft app: zero API keys, zero web server, one package (`Surfacekraft.A2ui.AgentSdk`).

## What it demonstrates

- Registering the bundled v1.0 Basic Catalog (`BasicCatalog.GetConfig(A2uiVersion.V10)`) with `A2uiGenerator`
- Negotiating renderer capabilities via `CreateProcessor(rendererCapabilities)`
- Parsing a complete Express `<a2ui>` reply with `ParseResponse(...)`
- Streaming the same reply in chunks with `OpenStream()` / `FinalizeStream()`

## Run

```powershell
dotnet run --project samples/getting-started/01-HelloA2ui/01-HelloA2ui.csproj
```

## External package usage

Outside this repository, reference the NuGet package instead of the local `<ProjectReference>`:

```powershell
dotnet add package Surfacekraft.A2ui.AgentSdk --prerelease
```
