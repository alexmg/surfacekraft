# 03 — Custom Catalog Source Generator (Offline Codegen)

Compile a custom A2UI v1.0 `catalog.json` schema into strongly-typed C# builders and enums at build time using `Surfacekraft.A2ui.SourceGenerator`.

## What it demonstrates

- Defining a minimal custom catalog (`Catalogs/status-catalog.json`) with two components (`StatusBanner`, `ServiceRow`) and a shared enum schema (`HealthStatus`, emitted as typed `StatusBannerStatus` / `ServiceRowStatus` enums)
- Generating `StatusCatalog` at compile time via `<AdditionalFiles A2uiCatalog="true" ... />`
- Calling `StatusCatalog.BuildSurfaceMessages(...)` and validating the output against the loaded catalog schema

## Run

```powershell
dotnet run --project samples/getting-started/03-CustomCatalogSourceGen/03-CustomCatalogSourceGen.csproj
```

## External package usage

In this repository, the `.csproj` explicitly imports `buildTransitive/Surfacekraft.A2ui.SourceGenerator.props` and adds the built analyzer DLL because it uses a `ProjectReference`. In an external project, reference the NuGet package instead—MSBuild imports the props and analyzer automatically:

```xml
<ItemGroup>
  <PackageReference Include="Surfacekraft.A2ui.AgentSdk" Version="0.1.0-preview.1" />
  <PackageReference Include="Surfacekraft.A2ui.SourceGenerator" Version="0.1.0-preview.1"
                    PrivateAssets="all"
                    OutputItemType="Analyzer"
                    ReferenceOutputAssembly="false" />
</ItemGroup>

<ItemGroup>
  <AdditionalFiles Include="Catalogs/status-catalog.json"
                   A2uiCatalog="true"
                   A2uiNamespace="MyApp.Ui"
                   A2uiClassName="StatusCatalog"
                   A2uiProtocolVersion="1.0" />
</ItemGroup>
```
