# Catalogs, Validation & Macros

`Surfacekraft.A2ui.AgentSdk` gives you fine-grained control over what components and functions an LLM is allowed to generate, validates every structural and schema invariant before messages reach the client, and lets you define reusable server-side **Macros** that expand into standard UI primitives.

---

## Working with Catalogs

### 1. Bundled Basic Catalog

Every protocol version (`V08`, `V09`, `V091`, `V10`) ships with the official A2UI Basic Catalog embedded directly in `Surfacekraft.A2ui.AgentSdk`—no external files required:

```csharp
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;

// Load as an A2uiCatalog instance
A2uiCatalog v10Catalog = BasicCatalog.GetCatalog(A2uiVersion.V10);

// Or wrap in a CatalogConfig (ready for A2uiGenerator or A2uiAgentBuilder)
CatalogConfig v10Config = BasicCatalog.GetConfig(
    A2uiVersion.V10,
    examplesPath: "Examples/v10"); // optional directory of JSON example files
```

The v0.9 / v1.0 Basic Catalog includes 18 standard components:
- **Typography & Media:** `Text`, `Image`, `Icon`, `Video`, `AudioPlayer`, `Divider`
- **Layout & Containers:** `Row`, `Column`, `List`, `Card`, `Tabs`, `Modal`
- **Interactive & Form Inputs:** `Button`, `TextField`, `CheckBox`, `ChoicePicker`, `Slider`, `DateTimeInput`

### 2. Loading Custom Catalogs

Load your own custom catalog JSON Schema from disk or an in-memory `JsonObject`:

```csharp
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Schema;

// Load from a file path into a CatalogConfig
CatalogConfig customConfig = CatalogConfig.FromPath(
    catalogPath: "Catalogs/analytics-catalog.json",
    protocolVersion: "1.0");

// Or parse an in-memory JsonObject directly
JsonObject rawSchema = JsonNode.Parse(File.ReadAllText("Catalogs/analytics-catalog.json"))!.AsObject();
A2uiCatalog customCatalog = A2uiCatalog.FromJson(
    rawSchema,
    protocolVersion: "1.0",
    catalogId: "https://example.com/catalogs/analytics/v1/catalog.json");
```

### 3. Pruning & Deriving Catalogs

Large catalogs increase prompt token usage and give models unnecessary choices. You can prune a catalog to a focused subset of components and functions without editing the underlying JSON file:

```csharp
using Surfacekraft.A2ui.AgentSdk.CatalogTransformers;
using Surfacekraft.A2ui.AgentSdk.Schema;

// Option A: Attach CatalogTransformers to CatalogConfig
var prunedConfig = new CatalogConfig(
    v10Catalog,
    transformers:
    [
        new ComponentPruningTransformer(["Card", "Column", "Row", "Text", "Button", "TextField"]),
        new FunctionPruningTransformer(["required", "email", "formatString"]),
    ]);

// Option B: Prune or derive a new A2uiCatalog directly
A2uiCatalog compactCatalog = v10Catalog.WithPruning(
    allowedComponents: ["Card", "Column", "Text", "Button"],
    allowedFunctions: ["formatString"]);

A2uiCatalog derivedCatalog = v10Catalog.Derive(
    catalogId: "https://example.com/catalogs/minimal-dialog.json",
    components: ["Card", "Column", "Text", "Button"],
    instructions: "Keep dialogs concise with at most one primary action button.");
```

### 4. Capability Negotiation & Multiple Catalogs

Register one or more catalogs with `A2uiGenerator`. When `CreateProcessor(rendererCapabilities)` runs, `CatalogResolver` matches the client's `supportedCatalogIds` (and optional inline catalogs when `acceptsInlineCatalogs: true`) against your registered catalogs:

```csharp
var generator = new A2uiGenerator(
    catalogs: [customConfig, BasicCatalog.GetConfig(A2uiVersion.V10)],
    acceptsInlineCatalogs: false);

var clientCapabilities = new JsonObject
{
    ["1.0"] = new JsonObject
    {
        ["supportedCatalogIds"] = new JsonArray(
            "https://example.com/catalogs/analytics/v1/catalog.json",
            BasicCatalog.GetCatalog(A2uiVersion.V10).CatalogId),
    },
};

var processor = generator.CreateProcessor(clientCapabilities);
```

---

## Validation, Stateful Surfaces & Payload Repair

LLMs occasionally hallucinate component names, omit required properties, create orphan components unreachable from `root`, introduce reference cycles, or output smart quotes and trailing commas in JSON. **Surfacekraft** catches and handles these automatically.

### `A2uiValidator` & `ValidationConfig`

Every `A2uiCatalog` exposes a `Validator` (`A2uiValidator`) that checks:
- **JSON Schema compliance:** Message envelopes, required fields, property types, `oneOf`/`anyOf` unions, and `@`-mixin rules.
- **Component integrity:** Duplicate IDs, missing `root` component on new surfaces, and dangling child references.
- **Topology:** Cycle detection, orphan component detection, and `allowedParents` / `allowedChildren` catalog constraints.
- **Recursion & path bounds:** Maximum component/expression nesting depth and valid JSON Pointer data-binding syntax.

```csharp
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;

try
{
    // Strict validation (default): no orphans, no dangling refs, root required on createSurface
    v10Catalog.Validator.Validate(messagesJsonArray, config: ValidationConfig.Strict);
}
catch (A2uiValidationError ex)
{
    Console.Error.WriteLine($"Validation failed [{ex.Code}] at {ex.Path}: {ex.Message}");
    foreach (A2uiErrorDetail detail in ex.Details)
    {
        Console.Error.WriteLine($"  - {detail.Path}: {detail.Message} ({detail.Code})");
    }
}
```

Use `ValidationConfig.Relaxed` (or construct a custom `ValidationConfig` with `allowOrphanComponents`, `allowDanglingReferences`, `allowMissingRoot`, `allowedMessages`, or `maxDepth`) when validating partial, in-progress fragments.

### Multi-Turn Surface Tracking with `RendererState`

When an agent updates an existing surface on Turn 2 (emitting only `updateComponents` or `updateDataModel` without repeating `createSurface`), validating Turn 2 in isolation lacks knowledge of components created on Turn 1.

`RendererState` tracks active surfaces, their negotiated `catalogId`, component graphs, and data models across turns:

```csharp
using Surfacekraft.A2ui.AgentSdk.Utils;

// Create a state tracker bound to the processor's active catalogs
RendererState state = processor.CreateState();

// Turn 1: creates surface "dashboard" and updates state in place
var turn1Parts = processor.ParseResponse(turn1Reply, state: state);

// Turn 2: validates incremental updateComponents / updateDataModel against Turn 1's graph!
var turn2Parts = processor.ParseResponse(turn2Reply, state: state);

// Inspect current surface state at any time
SurfaceState? dashboard = state.GetSurface("dashboard");
```

### Repairing Raw JSON with `PayloadFixer`

When accepting raw JSON strings from LLM tool calls (such as `SendA2uiToClientToolset`), `PayloadFixer` normalizes curly smart quotes (`“...”` → `"..."`), strips trailing commas before `]` or `}`, and surfaces clear hints for unescaped backslashes:

```csharp
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Parser;

JsonArray repairedMessages = PayloadFixer.ParseAndFix(rawModelJson);
```

---

## Server-Side Composite Macros (`MacroExpander`)

**Macros** let you expose high-level, domain-specific components (like `FlightCard`, `ProductCard`, or `KpiSummaryTile`) to the LLM while expanding them on the server into standard primitive components (`Card`, `Row`, `Column`, `Text`, `Badge`, `Button`) before sending operations to the frontend.

**Why use macros?**
- **Zero frontend deployment required:** The browser only needs to know standard primitive components.
- **Smaller, more consistent LLM output:** The model emits `FlightCard(airline="ANA", from="HND", to="KIX", depart="08:15", arrive="09:30", price="$140")` instead of 25 lines of layout boilerplate.
- **Data-binding aware:** Macro parameters (`DynamicString`, `DynamicNumber`, `Action`, etc.) work seamlessly with both literal values and `$path` data bindings.

### Defining and Expanding a Macro

```csharp
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

// 1. Define a v1.0 composite macro
var metricCardMacro = new MacroDefinition(
    name: "MetricCard",
    parameters:
    [
        new MacroParameter("label", MacroParameterKind.DynamicString, Required: true),
        new MacroParameter("value", MacroParameterKind.DynamicString, Required: true),
        new MacroParameter("caption", MacroParameterKind.DynamicString, Required: false),
        new MacroParameter("onRefresh", MacroParameterKind.Action, Required: false),
    ],
    description: "Compact KPI tile displaying a metric label, prominent value, optional caption, and optional refresh button.",
    targetVersion: MacroVersionFamily.V10,
    expand: ctx =>
    {
        var label = ctx.Get("label");
        var value = ctx.Get("value");
        var caption = ctx.Get("caption");
        var onRefresh = ctx.GetOptionalAction("onRefresh");

        var children = new List<MacroNode>
        {
            new("Text", new Dictionary<string, object?> { ["text"] = label, ["variant"] = "caption" }),
            new("Text", new Dictionary<string, object?> { ["text"] = value, ["variant"] = "body" }),
        };

        if (caption is not null)
        {
            children.Add(new("Text", new Dictionary<string, object?> { ["text"] = caption, ["variant"] = "caption" }));
        }

        if (onRefresh is not null)
        {
            children.Add(new(
                "Button",
                new Dictionary<string, object?>
                {
                    ["action"] = onRefresh,
                    ["variant"] = "borderless",
                    ["child"] = new MacroNode("Text", new Dictionary<string, object?> { ["text"] = "Refresh" }),
                }));
        }

        return new MacroNode(
            "Card",
            new Dictionary<string, object?>
            {
                ["child"] = new MacroNode("Column", new Dictionary<string, object?> { ["children"] = children }),
            });
    });

// 2. Create a MacroExpander backed by your transport catalog
A2uiCatalog baseCatalog = BasicCatalog.GetCatalog(A2uiVersion.V10);
var expander = new MacroExpander(
    macros: [metricCardMacro],
    baseCatalogs: [baseCatalog],
    protocolVersion: "1.0");

// 3. Build an inference catalog that includes MetricCard for LLM prompt generation & parsing
A2uiCatalog inferenceCatalog = expander.TransformToInferenceCatalog(baseCatalog);

// 4. Lower compiled inference messages into pure BasicCatalog transport primitives
IReadOnlyList<JsonObject> transportMessages = expander.TransformToTransport(compiledMessages);
```

> [!TIP]
> Using `Surfacekraft.A2ui.Extensions.AI`? Pass `MacroExpander = expander` directly on `A2uiChatClientOptions` and `A2uiChatClient` will automatically expand every streamed and batch message batch before emitting `A2uiMessagesContent`!
