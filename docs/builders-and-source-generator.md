# Fluent C# Builders & Roslyn Source Generator

Not every UI surface needs an LLM to author it. **Surfacekraft** lets you build, validate, serialize, and deserialize A2UI component trees directly in strongly-typed C#—either using the built-in `v0.9` / `v1.0` Basic Catalog builders in `Surfacekraft.A2ui.AgentSdk`, or by compiling your own custom `catalog.json` schemas at build time with `Surfacekraft.A2ui.SourceGenerator`.

---

## Built-In Fluent Component Builders (`Surfacekraft.A2ui.AgentSdk.Builder`)

`Surfacekraft.A2ui.AgentSdk` ships complete strongly-typed component, enum, dynamic binding, action, and function models for both:
- **`Surfacekraft.A2ui.AgentSdk.Builder.V10`** *(A2UI v1.0 — `@path`, `@call`, `@catalogId`, `@accessibility`, `@metadata`, `@checks`)*
- **`Surfacekraft.A2ui.AgentSdk.Builder.V09`** *(A2UI v0.9 — `path`, `call`, `accessibility`, `checks`)*

### Building and Flattening a v1.0 Surface in C#

Write natural nested C# trees, then call `ComponentTreeFlattener.Flatten(...)` to perform two-pass ID reservation and depth-first post-order flattening into A2UI wire JSON objects:

```csharp
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Builder;
using Surfacekraft.A2ui.AgentSdk.Builder.V10;
using static Surfacekraft.A2ui.AgentSdk.Builder.V10.ComponentBuilderNodeExtensions;

// 1. Construct a nested v1.0 component tree
var root = new Card(
    new Column(
    [
        new Text(
            "Account Settings",
            variant: TextVariant.Body,
            accessibility: new AccessibilityAttributes(label: "Account Settings Heading")),

        new Text(new FormatString("Signed in as ${/user/email}")),

        new TextField(
            label: "Display Name",
            value: new DataBinding("/user/displayName"),
            checks:
            [
                new CheckRule(
                    new Required(new DataBinding("/user/displayName")),
                    "Display name cannot be empty"),
            ]),

        new ChoicePicker(
            options:
            [
                new ChoicePickerOption("Light", "light"),
                new ChoicePickerOption("Dark", "dark"),
            ],
            value: new DataBinding("/prefs/theme"),
            label: "Theme",
            variant: ChoicePickerVariant.MutuallyExclusive),

        new Button(
            child: new Text("Save Changes"),
            action: A2uiAction.FromEvent(new ActionEvent(
                "save_settings",
                context: new Dictionary<string, DynamicValue>
                {
                    ["displayName"] = new DataBinding("/user/displayName"),
                    ["theme"] = new DataBinding("/prefs/theme"),
                },
                userMessage: "Saving account settings")),
            variant: ButtonVariant.Primary),
    ]),
    id: "root")
    .WithExtension("analytics_section", "settings");

// 2. Flatten the hierarchical C# tree into flat A2UI component JsonObjects
List<JsonObject> flatComponents = ComponentTreeFlattener.Flatten(root);

// 3. Wrap into typed v1.0 wire messages (or pass directly to A2uiSurfaceEmitter)
var createMsg = new CreateSurfaceMessage(
    new CreateSurface(
        surfaceId: "settings-card",
        catalogId: BasicCatalogV10.CatalogId)).ToJsonObject();

var updateMsg = new UpdateComponentsMessage(
    new UpdateComponents(
        surfaceId: "settings-card",
        components: flatComponents)).ToJsonObject();
```

### Key Builder Capabilities

- **Implicit Dynamic Values (`DynamicString`, `DynamicNumber`, `DynamicBoolean`, `DynamicStringList`):** Pass plain C# literals (`"Hello"`, `42`, `true`), `new DataBinding("/path")`, or `new FunctionCall(...)` directly to any dynamic property—implicit conversions keep call sites clean while rejecting accidental primitive coercions (such as `"true"` for a boolean).
- **Forward-Compatible `OpenEnum<TEnum>`:** Strict enum parsing rejects typos by default (`BuilderValidationOptions.Strict`), while `FromJson(json, BuilderValidationOptions.OpenEnums)` preserves unknown future enum strings (`IsKnown == false`) without throwing.
- **Deterministic Two-Pass ID Allocation:** Author-supplied `id` values are reserved in Pass 1 so auto-allocated child IDs never collide, and template subtrees (`DynamicChildList`) automatically scope child IDs by slot prefix.
- **Round-Trip Deserialization (`FromJson`):** Rehydrate wire component objects back into typed C# nodes via `BasicCatalogV10.FromJson(jsonObj)` (or per-component `Text.FromJson(jsonObj)`), rejecting unknown extra fields and missing required properties with `A2uiValidationError`.

---

## Compile-Time Custom Catalogs (`Surfacekraft.A2ui.SourceGenerator`)

When your frontend defines custom UI components (for example, `KanbanBoard`, `StockChart`, `CodeDiffViewer`, or a custom design system), **`Surfacekraft.A2ui.SourceGenerator`** reads your `v0.9` or `v1.0` catalog JSON schema at compile time and generates a complete, zero-reflection C# builder API.

### 1. Project Setup

Reference both `Surfacekraft.A2ui.AgentSdk` and `Surfacekraft.A2ui.SourceGenerator`, then add your catalog JSON file(s) as `<AdditionalFiles>` with `A2uiCatalog="true"`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Surfacekraft.A2ui.AgentSdk" Version="0.1.0-preview.1" />
    <PackageReference Include="Surfacekraft.A2ui.SourceGenerator" Version="0.1.0-preview.1"
                      PrivateAssets="all"
                      OutputItemType="Analyzer"
                      ReferenceOutputAssembly="false" />
  </ItemGroup>

  <ItemGroup>
    <AdditionalFiles Include="Catalogs/crm-catalog.json"
                     A2uiCatalog="true"
                     A2uiNamespace="MyCompany.Crm.Ui"
                     A2uiClassName="CrmCatalog" />
  </ItemGroup>

</Project>
```

### 2. Using the Generated Catalog API

For a catalog configured with `A2uiClassName="CrmCatalog"` in `MyCompany.Crm.Ui`, the generator emits:
- Strongly-typed component classes (`DealCard`, `PipelineStage`, `ContactRow`, etc.) inheriting from `ComponentBuilderNode`.
- Strongly-typed C# enums and nested object item records for inline schema objects/unions.
- Static factory methods, binding helpers (`Literal`, `Path`, `Each`, `Event`), `Functions.*` helpers, `FromJson(...)` deserializers, and `BuildSurfaceMessages(...)` on `CrmCatalog`:

```csharp
using System.Text.Json.Nodes;
using MyCompany.Crm.Ui;

// Build a surface tree with full IntelliSense and compile-time type checking
var root = CrmCatalog.Column(
    CrmCatalog.DealCard(
        title: CrmCatalog.Path("/deal/name"),
        amount: CrmCatalog.Literal("$48,000"),
        stage: DealStage.Negotiation,
        onApprove: CrmCatalog.Event("approve_deal", new()
        {
            ["dealId"] = CrmCatalog.Path("/deal/id"),
        }))
).WithId("root");

var initialData = new JsonObject
{
    ["deal"] = new JsonObject
    {
        ["id"] = "DEAL-104",
        ["name"] = "Contoso Enterprise Renewal",
    },
};

// Emit ready-to-send A2UI JSON envelopes (createSurface + updateComponents + updateDataModel)
IReadOnlyList<JsonObject> messages = CrmCatalog.BuildSurfaceMessages(
    surfaceId: "deal-overview",
    root: root,
    dataModel: initialData);
```

### 3. MSBuild Configuration Reference

Customize code generation per `<AdditionalFiles>` item (or globally via `<A2uiGeneratorNamespace>`):

| Metadata / Property | Scope | Default | Description |
|---|---|---|---|
| `A2uiCatalog` | `AdditionalFiles` | Auto-detected when set to `"true"` | Marks a `.json` file as an A2UI catalog input (`"true"` or `"false"`). |
| `A2uiNamespace` | `AdditionalFiles` | `<A2uiGeneratorNamespace>` or `<RootNamespace>` | Target C# namespace for generated types. |
| `A2uiClassName` | `AdditionalFiles` | Derived from file name / `catalogId` | Name of the static catalog entry-point class (e.g., `CrmCatalog`). |
| `A2uiProtocolVersion` | `AdditionalFiles` | Catalog's `protocolVersion` (or `"0.9"`) | Overrides protocol family (`"0.9"`, `"0.9.1"`, or `"1.0"`). |
| `A2uiIncludeComponents` | `AdditionalFiles` | *(All components)* | Comma/semicolon-separated allowlist of component names to emit. |
| `A2uiExcludeComponents` | `AdditionalFiles` | *(None)* | Comma/semicolon-separated list of components to skip (useful for server-only macros). |
| `A2uiAccessibility` | `AdditionalFiles` | `"public"` | Generated type visibility (`"public"` or `"internal"`). |
| `A2uiEmitDefaultCatalogId` | `AdditionalFiles` | `"false"` | When `"true"`, stamps `[DefaultCatalogId(...)]` onto generated v1.0 components so `@catalogId` is populated automatically. |
| `<A2uiGeneratorNamespace>` | `PropertyGroup` | `<RootNamespace>` | Project-wide fallback namespace for all generated catalogs. |

### 4. Compiler Diagnostics

`Surfacekraft.A2ui.SourceGenerator` reports actionable Roslyn diagnostics at build time if a catalog schema is malformed:

| Diagnostic ID | Severity | Cause |
|---|---|---|
| `A2UI0001` | Error | Catalog file contains invalid JSON syntax. |
| `A2UI0002` | Error | File marked with `A2uiCatalog="true"` does not define a valid catalog object with `components`. |
| `A2UI0003` | Error | `A2uiProtocolVersion` specifies an unsupported version (expected `0.9`, `0.9.1`, or `1.0`). |
| `A2UI0004` | Warning | Non-fatal schema construct warning encountered while emitting a component or property. |
