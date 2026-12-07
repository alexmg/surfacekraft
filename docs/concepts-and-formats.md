# Core Concepts & Inference Formats

Understanding a few core **A2UI** concepts makes every package in **Surfacekraft** intuitive to use—whether an LLM is generating UI on the fly or you are constructing surfaces in C#.

---

## Core A2UI Concepts

### 1. Surfaces

A **Surface** (identified by a `surfaceId` such as `"order-summary"` or `"ui-4f9a1c"`) is a self-contained, live UI region rendered inside a conversation or application layout.

- An agent creates a surface (`createSurface` in `v0.9+`), populates or updates its component graph (`updateComponents`), and populates or mutates its reactive state (`updateDataModel`).
- Multiple surfaces can coexist in the same conversation, be updated incrementally across follow-up turns, or be removed (`deleteSurface`).

### 2. Flat Component Graph

On the wire, A2UI represents component trees as a **flat list of JSON objects** where parent components reference children by `id` rather than deeply nesting JSON objects:

```json
[
  {
    "version": "1.0",
    "createSurface": {
      "surfaceId": "profile-card",
      "catalogId": "https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"
    }
  },
  {
    "version": "1.0",
    "updateComponents": {
      "surfaceId": "profile-card",
      "components": [
        { "id": "name_txt", "component": "Text", "text": { "@path": "/user/name" }, "variant": "caption" },
        { "id": "save_lbl", "component": "Text", "text": "Save Profile" },
        {
          "id": "save_btn",
          "component": "Button",
          "child": "save_lbl",
          "variant": "primary",
          "action": { "event": { "name": "save_profile" } }
        },
        { "id": "root", "component": "Card", "child": "main_col" },
        { "id": "main_col", "component": "Column", "children": ["name_txt", "save_btn"] }
      ]
    }
  }
]
```

**Why a flat graph?**
- **Progressive streaming:** Components can arrive and render one by one without waiting for deeply nested closing braces (`}}]}]}`).
- **Targeted updates:** Updating a single button or label in a 50-component dashboard only requires sending one updated component entry with the same `id`, not regenerating the entire tree.
- **Easy authoring in Surfacekraft:** You rarely have to write flat component IDs by hand—both the **Express DSL** (for LLMs) and **Fluent C# Builders** (`ComponentTreeFlattener`) let you write natural nested trees and compile them into flat, depth-first post-order A2UI messages automatically.

### 3. Data Model & Reactive Bindings

A2UI cleanly separates **structure** (`components`) from **state** (`dataModel`):

- Components bind properties to JSON Pointer paths in the surface's data model (`{"@path": "/user/name"}` in `v1.0`, or `{"path": "/user/name"}` in `v0.9`).
- Input components (`TextField`, `CheckBox`, `ChoicePicker`, `Slider`, `DateTimeInput`) two-way bind to data model paths so user edits update client state immediately without round-tripping to the LLM.
- Dynamic list templates (`_template` in Express, `TemplateChildList` in C# builders) iterate over an array path (e.g., `/items`) and resolve relative bindings (e.g., `title`, `price`) per item.

### 4. Actions, Client Checks & Functions

- **Server-side Events:** User interactions (such as clicking a `Button`) dispatch structured `action` events containing an event `name` and bound `context` values back to the agent. In `v1.0`, actions can also specify `userMessage` to display a human-readable chat message on the user's behalf.
- **Client-side Validation (`@checks` / `checks`):** Input components can attach synchronous client validation rules—such as `required`, `email`, `regex`, `length`, or `numeric`—with custom validation failure messages.
- **Functions (`@call` / `call`):** Properties and check rules can invoke pure client functions (such as `formatString`, `formatNumber`, `openUrl`) or, in `v1.0`, participate in bidirectional agent/renderer RPC.

### 5. Catalogs & Capability Negotiation

A **Catalog** (`A2uiCatalog`) is a JSON Schema document identified by a `catalogId` URI that declares every component, property, enum, and function a renderer understands.

When a client connects, it sends its `rendererCapabilities` (listing supported protocol versions and `supportedCatalogIds`). `A2uiGenerator.CreateProcessor(rendererCapabilities)` selects the best matching catalog(s) so your agent never emits components the client cannot render.

---

## Inference Formats: Express DSL vs DirectJson

When an LLM generates A2UI, **Surfacekraft** supports two first-class inference formats that compile to the **exact same wire JSON**:

| Feature | **Express DSL** (`ExpressFormat`) | **DirectJson** (`DirectJsonFormat`) |
|---|---|---|
| **Sentinel tags** | `<a2ui> ... </a2ui>` | `<a2ui-json> ... </a2ui-json>` |
| **Syntax** | Concise Python/Swift-like constructor calls | Raw A2UI JSON message objects/arrays |
| **Token usage & latency** | **Significantly lower** (no repeated JSON keys, quotes, or manual ID wiring) | Higher (verbose JSON envelopes & explicit component IDs) |
| **Streaming granularity** | Statement-by-statement progressive compilation via `ExpressStreamSession` | Incremental JSON token & array item streaming via `DirectJsonResponseStream` |
| **Prompt size** | Compact positional signatures generated from catalog schema | Pruned JSON Schema definitions (`DirectJsonSchemaPrompt`) |
| **Recommended role** | **Primary format** (`DefaultFormat = A2uiInferenceFormat.Express`) | **Automatic fallback** or strict JSON-only workflows |

---

## A2UI Express DSL Tour

`ExpressFormat` (the default in `A2uiGenerator` and `A2uiChatClient`) teaches the model a minimal, unambiguous grammar surrounded by `<a2ui>` and `</a2ui>` tags:

```text
<a2ui>
surface("checkout-card")

# Populate initial data model paths directly
$/order/total = "$128.00"
$/order/email = ""
$/order/items = [
  { name: "Mechanical Keyboard", qty: 1 },
  { name: "USB-C Cable", qty: 2 }
]

# Reusable item template using relative '$' bindings
itemRow = Row([Text($name), Text(formatString("x${qty}"))], justify="spaceBetween")

# Entry point must be assigned to 'root'
root = Card(
  Column([
    Text("Checkout", variant="body"),
    List(_template($/order/items, itemRow)),
    Divider(),
    TextField("Receipt Email", ?required, ?email("Enter a valid email"), value=$/order/email),
    Row([
      Text(formatString("Total: ${/order/total}"), variant="caption"),
      Button(
        Text("Pay Now"),
        action=Event("submit_payment", { email: $/order/email }, userMessage="Submitting payment"),
        variant="primary"
      )
    ], justify="spaceBetween", align="center")
  ])
)
</a2ui>
```

### Key Express Syntax Rules

1. **Inline or variable components:** Assign constructors to variables (`header = Text("Hi")`) or nest them inline (`Card(Text("Hi"))`). Positional and keyword (`variant="caption"`) arguments can be mixed, with `_` skipping positional slots.
2. **Single `root` entry point:** Every surface component tree assigns its top-level component to `root`.
3. **Data bindings (`$`):**
   - `$/path/to/value` binds to an absolute JSON Pointer in the surface's `dataModel`.
   - `$field` binds to a relative path inside a `_template(...)` list item scope (and bare `$` binds to the current item itself).
   - `$/path/to/value = ...` writes initial data into an `updateDataModel` operation.
4. **Validation checks (`?`):** Prefix check functions with `?`, optionally appending a custom error message as the final string argument (for example, `?required("Name is required")` or `?regex("^[0-9]{5}$", "Postal code must be 5 digits")`).
5. **Events (`Event`):** `Event("event_name", { key: $/bound/path }, userMessage="...")` compiles to an A2UI action event object.
6. **Templates (`_template`):** `_template($/items, itemComponentVar)` compiles to a template `ChildList`.
7. **Surface commands:** `surface("my-id")` targets a specific surface ID; `deleteSurface("my-id")` emits a `deleteSurface` operation.

---

## Switching Formats & Decompiling Between Them

### Using Express or DirectJson Explicitly

```csharp
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Processor;

var catalogConfig = BasicCatalog.GetConfig(A2uiVersion.V10);
var generator = new A2uiGenerator([catalogConfig]);

// Create an Express processor (default) with a specific default surface ID
A2uiRequestProcessor expressProcessor = generator.CreateProcessor(
    capabilities,
    new ExpressFormatFactory(surfaceId: "main-surface"));

// Or create a DirectJson processor (<a2ui-json>...</a2ui-json>)
A2uiRequestProcessor jsonProcessor = generator.CreateProcessor(
    capabilities,
    new DirectJsonFormatFactory());
```

### Decompiling Wire JSON Back to Express DSL

`Surfacekraft.A2ui.AgentSdk` includes full bidirectional decompilation (`ExpressDecompiler` and `DirectJsonDecompiler`). This is especially useful for:
- **Multi-turn editing:** Converting an existing surface from conversation history back into compact `<a2ui>` Express DSL so the LLM can read and update it cleanly.
- **Few-shot examples:** Authoring canonical JSON examples once and automatically rendering them as Express DSL inside `ExpressPromptGenerator`.
- **Developer tooling:** Powering live JSON ↔ Express inspector tabs (see `MapA2uiExpressEndpoint` in `Surfacekraft.A2ui.Hosting.AgUi`).

```csharp
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

var catalog = BasicCatalog.GetCatalog(A2uiVersion.V10);
var decompiler = new ExpressDecompiler([catalog], version: "1.0");

// Convert compiled A2UI JSON messages back into <a2ui>...</a2ui> Express DSL
string expressText = decompiler.Decompile(compiledMessages, includeTags: true);
```
