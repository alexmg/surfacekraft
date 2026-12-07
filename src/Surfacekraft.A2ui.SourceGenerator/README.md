# Surfacekraft.A2ui.SourceGenerator

Incremental Roslyn C# Source Generator that compiles A2UI `v0.9` and `v1.0` catalog JSON schemas into strongly-typed C# component builders, data models, enums, and catalog function helpers at compile time.

## Features

- **Zero Runtime Reflection:** Generates strongly-typed component records, required/optional property builders, dynamic value bindings (`Literal`, `@path`, `@call`), and child slot helpers directly from `<AdditionalFiles>` catalog JSON.
- **MSBuild Metadata Customization:** Configure namespace, generated catalog class name, protocol version, and component exclusions via `AdditionalFiles` item metadata (`A2uiCatalog`, `A2uiNamespace`, `A2uiClassName`, `A2uiProtocolVersion`, `A2uiExcludeComponents`).
- **Analyzer Packaging:** Ships as a `DevelopmentDependency` `netstandard2.0` Roslyn analyzer with `buildTransitive` MSBuild property visibility rules.

## Quick Start

Reference `Surfacekraft.A2ui.AgentSdk` alongside `Surfacekraft.A2ui.SourceGenerator` and register your catalog JSON as an `AdditionalFiles` item:

```xml
<ItemGroup>
  <AdditionalFiles Include="Catalogs/my-catalog.json"
                   A2uiCatalog="true"
                   A2uiNamespace="MyApp.Catalogs"
                   A2uiClassName="MyAppCatalog" />
</ItemGroup>
```
