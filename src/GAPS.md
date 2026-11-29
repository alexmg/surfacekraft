# .NET Agent SDK — Implementation Gaps & Required Work

**NOTE: THIS IS AN OLDER DOCUMENT - DON'T ASSUME ANYTHING IN THIS IS CORRECT OR UP TO DATE**

This document tracks known gaps between the [Agent SDK Development Guide](https://github.com/a2ui-project/a2ui/blob/main/agent_sdks/agent_sdk_guide.md) and the current .NET implementation. It is intended to be updated as items are completed.

---

## Missing Implementation

### ~~1. `A2uiTemplateManager` (Guide §2 — Standard Implementations)~~ ✅ Completed

The guide specifies two `IInferenceStrategy` implementations. Only `A2uiSchemaManager` exists.

- ~~Implement `A2uiTemplateManager` — a prompt generator that works from predefined UI templates or static structures, rather than dynamically loading catalogs.~~

`A2uiTemplateManager` is now implemented in `src/A2ui.AgentSdk/Schema/A2uiTemplateManager.cs`. It accepts a list of named `UiTemplate` records (each with `Name`, `Instructions`, and optional `Examples`), selects the active template using the same `supportedCatalogIds` matching logic as `A2uiSchemaManager`, and injects the pre-written instructions and examples into the system prompt via the `includeSchema` / `includeExamples` flags. Tests are in `tests/A2ui.AgentSdk.Tests/TemplateManagerTests.cs`.

---

### ~~2. Streaming Parser — `A2uiStreamParser` (Guide §1, §5)~~ ✅ Completed

The guide explicitly requires the ability to parse LLM output **as it streams**, with chunk buffering and incremental `ResponsePart` yielding. The current `Parser.ParseResponseToParts` is batch-only.

- ~~Implement `A2uiStreamParser` with a `ProcessChunk(string chunk)` method that buffers incoming text and yields `ResponsePart` objects progressively as complete `<a2ui-json>...</a2ui-json>` blocks are detected.~~
- ~~Handle edge cases: split tags across chunk boundaries, multiple blocks per response, interleaved conversational text.~~
- ~~The conformance suite `agent_sdks/conformance/suites/streaming_parser.yaml` must pass once implemented.~~

`A2uiStreamParser` is now implemented in `src/A2ui.AgentSdk/Parser/`. The abstract base class handles character-level JSON parsing with brace-depth tracking, topology analysis, placeholder injection, and partial component sniffing. Concrete implementations `A2uiStreamParserV08` and `A2uiStreamParserV09` handle v0.8 and v0.9 protocol specifics. A supporting utility `ComponentTopologyHelpers` provides topology analysis. All 35 test cases in `agent_sdks/conformance/suites/streaming_parser.yaml` pass via the conformance harness `tests/A2ui.AgentSdk.Tests/Conformance/StreamingParserConformanceTests.cs`. The `A2uiValidator` was also enhanced with catalog-schema required-field validation and v0.9 message body required-field validation.

---

### ~~3. Part Converters (Guide §9)~~ ✅ Completed

Both required Part Converters are now implemented:

- ~~**Tool-to-Part**: Intercepts a `SendA2uiToClientToolset` success response (which contains validated JSON) and wraps it into an `A2uiDataPart`.~~
- ~~**Text-to-Part**: Takes streamed LLM text, runs it through the parser (or streaming parser), and emits `A2uiDataPart` objects.~~

Part converters are now implemented in `src/A2ui.AgentSdk.AgentFramework/PartConverters.cs`:

- `ToolToPartConverter.ConvertFromToolResult(...)` maps successful `SendA2uiToClientToolset` outputs (`validated_a2ui_json`) into `A2uiDataPart` transport payloads.
- `TextToPartConverter.ConvertText(...)` converts tagged batch LLM output into `A2uiDataPart` payloads using `Parser.ParseResponseToParts`.
- `TextToPartConverter.ProcessChunk(...)` supports streaming conversion by running chunks through `A2uiStreamParser` and emitting A2UI transport parts as payloads become available.

Coverage is in `tests/A2ui.AgentSdk.AgentFramework.Tests/PartConvertersTests.cs`.

---

### ~~4. Event Converters (Guide §9)~~ ✅ Completed

Event converters are now implemented in `src/A2ui.AgentSdk.AgentFramework/EventConverters.cs`.

- `EventToPartConverter<TEvent>` intercepts framework events and applies existing part converters without requiring changes to core agent logic.
- `TextEventExtractor<TEvent>` and `ToolResultEventExtractor<TEvent>` let each host framework map its native event type into the converter.
- `ConvertEvent(...)` handles tool-result and tagged-text extraction per event.
- `ConvertAsync(...)` wraps an `IAsyncEnumerable<TEvent>` stream and returns `EventConversionResult<TEvent>` entries with converted A2UI parts.

Coverage is in `tests/A2ui.AgentSdk.AgentFramework.Tests/EventConvertersTests.cs`.

---

### ~~5. MIME Type Discrepancy (Guide §7)~~ ✅ Completed

MIME handling is now aligned with the reference Python/Kotlin implementations:

- `A2uiA2a.A2uiMimeType` is `application/a2ui+json` and is used for modern protocol versions (`v0.9.1+`).
- `A2uiA2a.LegacyA2uiMimeType` remains `application/json+a2ui` for backward compatibility with legacy flows (`null`, `v0.8`, `v0.9`).
- `A2uiA2a.IsA2uiPart(...)` accepts both MIME values.

Related docs and sample output were also aligned to the modern MIME type where appropriate.

---

## Missing & Thin Test Coverage

### `ValidatorTests.cs` (currently 2 tests)

Add tests for:

- [ ] Missing root component (`strictIntegrity = true`)
- [ ] Reference to non-existent component
- [ ] Self-reference detection
- [ ] Circular reference detection
- [ ] Orphaned component detection (unreachable from root)
- [ ] Global recursion depth limit (`> 50` levels)
- [ ] Function call recursion depth limit (`> 5` levels)
- [ ] Valid JSON Pointer path syntax passes
- [ ] Invalid path syntax rejected
- [ ] V0.8 message shapes accepted (`beginRendering`, `surfaceUpdate`, `dataModelUpdate`, `deleteSurface`)
- [ ] Unknown/invalid message type rejected for both V0.8 and V0.9
- [ ] `updateComponents` without `version: "v0.9"` rejected
- [ ] `strictIntegrity = false` allows missing root and orphans

---

### `ParserTests.cs` (currently 3 tests)

Add tests for:

- [ ] Multiple `<a2ui-json>` blocks in a single response
- [ ] Markdown code-block stripping (`` ```json `` / ` ``` ` inside tags)
- [ ] `HasA2uiParts` — returns `true` when both tags present, `false` otherwise
- [ ] Empty JSON content between tags throws
- [ ] Parser with `validator` argument validates payload and surfaces validation errors

---

### `SchemaManagerTests.cs` (currently 3 tests)

Add tests for:

- [ ] Inline catalog merging when `acceptsInlineCatalogs = true`
- [ ] Inline catalog provided but agent rejects it → throws
- [ ] No client-supported catalog matches agent catalogs → throws
- [ ] Schema modifier is applied to loaded catalog schema
- [ ] `includeExamples = true` includes example content in prompt
- [ ] V0.8 catalog selection and schema loading

---

### `A2uiAgentBuilderTests.cs` (currently 4 tests)

Add tests for:

- [ ] `BuildSystemPrompt` throws when role description is empty/whitespace
- [ ] `WithCatalogs(IEnumerable<>)` replaces all previously added catalogs
- [ ] `WithSchemaModifiers(IEnumerable<>)` replaces all previously added modifiers

---

### `SendA2uiToClientToolsetTests.cs` — **does not exist**

Create this file with tests for:

- [ ] `IsEnabled` returns result from the provider delegate
- [ ] `BuildInstructions` includes schema and examples when examples are non-empty
- [ ] `BuildInstructions` returns schema-only when examples are empty
- [ ] `SendA2uiJsonToClient` returns `validated_a2ui_json` on valid input
- [ ] `SendA2uiJsonToClient` returns `error` key on invalid JSON input
- [ ] `SendA2uiJsonToClient` returns `error` key on schema validation failure

---

### `A2uiCatalogTests.cs` — **does not exist**

Create this file with tests for:

- [ ] `WithPruning` removes disallowed components from catalog schema
- [ ] `WithPruning` removes disallowed messages from server-to-client schema
- [ ] `WithPrunedCommonTypes` only retains common types referenced by the current schema
- [ ] `RenderAsLlmInstructions` includes schema block markers, server-to-client schema, and catalog schema
- [ ] `RenderAsLlmInstructions` includes common types section when defined
- [ ] `LoadExamples` returns empty string for null/empty path
- [ ] `LoadExamples` with `validate = true` throws on invalid example JSON
- [ ] `CatalogId` throws when `catalogId` key is missing

---

### `SchemaModifiersTests.cs` — **does not exist**

Create this file with tests for:

- [ ] `RemoveStrictValidation` removes `"additionalProperties": false` entries
- [ ] `RemoveStrictValidation` preserves `"additionalProperties": true` entries
- [ ] `RemoveStrictValidation` operates recursively through nested objects and arrays

---

## Missing Conformance Test Harnesses

All currently applicable conformance suites now have harnesses.  The table below shows the full suite inventory after the submodule update to `7c70f259` (August 2026).

| Suite file | Harness | Status |
|---|---|---|
| `validator.yaml` | `Conformance/ValidatorConformanceTests.cs` | ✅ Passes |
| `catalog.yaml` | `Conformance/CatalogConformanceTests.cs` | ✅ Passes |
| `inference_format.yaml` (formerly `schema_manager.yaml`) | `Conformance/SchemaManagerConformanceTests.cs` | ✅ Passes |
| `streaming_parser.yaml` | `Conformance/StreamingParserConformanceTests.cs` | ✅ Passes — all 35 cases |
| `parser.yaml` | `Conformance/ParserConformanceTests.cs` | ✅ Passes |
| `a2a_integration.yaml` | `Conformance/A2aIntegrationConformanceTests.cs` | ✅ Passes |
| `adk_extensions.yaml` | `Conformance/AdkExtensionsConformanceTests.cs` | ✅ Passes |
| `accessibility.yaml` | `Conformance/AccessibilityConformanceTests.cs` | ⚠️ Renderer-only — all `accessibility_check` cases are acknowledged and skipped (require axe-core / accessibility tree, not applicable to the agent SDK) |
