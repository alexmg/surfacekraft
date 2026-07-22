# .NET SDK vs Python SDK Architecture Comparison

**Date**: Generated during alignment review session
**Scope**: `src/A2UI.AgentSdk/` vs `a2ui-project/a2ui` (Python SDK at `a2ui_agent/src/a2ui/`)
**Principle**: Alignment opportunities must not violate .NET conventions

---

## Executive Summary

The .NET SDK and Python SDK cover the same functional domain but differ in architectural style. The .NET implementation is solid and follows .NET idioms well (sealed classes, immutable records, Strategy pattern via `IInferenceStrategy`). The biggest gaps are:

1. **Missing v1_0 schema support** (spec compliance gap)
2. **No validation config presets** (Python has STRICT/RELAXED; .NET uses a raw `bool`)
3. **Generic exceptions instead of typed ones** (standard .NET pattern violation)
4. **No experiment flag mechanism** (v1_0 feature gating)
5. **No decompiler support** (one-way parsing only, Python has `decompile()`)

---

## Architecture Mapping: .NET → Python

| .NET Concept | Python Equivalent | Status |
|---|---|---|
| `A2uiSchemaManager` | `TransportFormat` + `A2uiCatalog` builder | Partial |
| `IInferenceStrategy` | `InferenceFormat` interface | ✅ Aligned |
| `BasicCatalogProvider` | `BasicCatalog.get_config()` | ✅ Aligned |
| `A2uiValidator` | Validation functions + `ValidationConfig` | ⚠️ Diverged |
| `A2uiResponseParser` | `BlockLexer` + `Parser` + `TransportParser` | ⚠️ Merged |
| `PayloadFixer` | `payload_fixer` utilities | ✅ Aligned |
| `CatalogConfig` | Pydantic `CatalogConfig` model | ✅ Aligned |
| `SendA2uiToClientToolset` | `SendA2uiToClientToolset` | ✅ Aligned |
| `PartConverters` / `EventConverters` | `PartConverters` / `EventConverters` | ✅ Aligned |
| `SchemaResourceLoader` | Resource loading utilities | ✅ Aligned |

---

## Gap Analysis

### GAP 1: Missing v1_0 Schema Support 🔴 High Priority

**Python**: Has full v1_0 coverage in `a2ui_agent/src/a2ui/inference_formats/transport_format.py`. Supports:
- `CallFunctionMessage` (server-initiated function calls)
- `ActionResponseMessage` (client action responses)
- Required `updateDataModel.value` field (explicit null deletion)
- `common_types.json` with `CallId`, `FunctionCall`, `ToolRef` definitions

**.NET**: Schema loading only covers v0.8, v0.9, v0.9.1 via:
```csharp
// A2uiConstants - missing V1_0
public const string Version08 = "v0.8";
public const string Version09 = "v0.9";
public const string Version091 = "v0.9.1";

// A2uiVersion enum - missing V1_0
public enum A2uiVersion { V08, V09, V091 }

// SchemaResourceLoader paths only for v08, v09, v091
```

**v1_0 spec changes to implement**:
1. `updateDataModel.value` is now **required** (not optional) - explicit null deletion semantics
2. New message types: `CallFunctionMessage`, `ActionResponseMessage`
3. `common_types.json` has new definitions (`CallId`, `FunctionCall`, `ToolRef`)
4. Basic catalog updated to `"specification/v1_0/catalogs/basic/catalog.json"`

**Submodule v1_0 resources available**:
- `A2UI/specification/v1_0/json/server_to_client.json` - full schema
- `A2UI/specification/v1_0/json/common_types.json` - new types
- `A2UI/specification/v1_0/catalogs/basic/catalog.json` - basic catalog

---

### GAP 2: No Validation Config Presets 🟡 Medium Priority

**Python**: Has a structured `ValidationConfig` with presets:
```python
@pydantic.dataclasses.dataclass(frozen=True)
class ValidationConfig:
    strict_integrity: bool = True
    validate_topology: bool = True
    validate_recursion_and_paths: bool = True

STRICT_VALIDATION = ValidationConfig(strict_integrity=True, validate_topology=True, ...)
RELAXED_VALIDATION = ValidationConfig(strict_integrity=False, validate_topology=True, ...)
```

**.NET**: Uses a raw `bool` parameter on every call:
```csharp
public void Validate(JsonNode node, string? rootId = null, bool strictIntegrity = true)
// Every caller must remember what `true`/`false` means
```

**Suggested .NET pattern** (follows standard .NET conventions):
```csharp
public sealed class ValidationConfig
{
    public bool StrictIntegrity { get; }
    public bool ValidateTopology { get; }
    public bool ValidateRecursionAndPaths { get; }

    public static ValidationConfig Strict { get; } = new(true, true, true);
    public static ValidationConfig Relaxed { get; } = new(false, true, true);
    
    private ValidationConfig(bool strictIntegrity, ...) { ... }
}
// Update: Validate(JsonNode node, ValidationConfig config = null) where null = Strict
```

---

### GAP 3: Generic Exceptions 🟡 Medium Priority

**Python**: Has typed exception hierarchy:
```python
class A2uiError(Exception): pass
class A2uiParseError(A2uiError): pass
class A2uiValidationError(A2uiError): pass
class A2uiCatalogError(A2uiError): pass
class A2uiErrorDetail(A2uiError):  # includes line/column info
    def __init__(self, message: str, line: int | None = None, column: int | None = None): ...
```

**.NET**: Uses generic `InvalidOperationException` everywhere:
```csharp
throw new InvalidOperationException("A2UI tags not found in response.");
throw new InvalidOperationException("Duplicate component ID...");
throw new InvalidOperationException("Failed to parse JSON...", ex);
```

**Suggested .NET pattern** (standard .NET exception hierarchy):
```csharp
namespace A2UI.AgentSdk.Exceptions;

public class A2uiError : Exception { protected A2uiError(string m) : base(m) {} }
public class A2uiParseError : A2uiError { public int? Line { get; } /* ... */ }
public class A2uiValidationError : A2uiError { /* ... */ }
public class A2uiCatalogError : A2uiError { /* ... */ }
```

This is **not** Python alignment but rather following standard .NET exception design guidelines. Python happens to use the same pattern, which is a bonus.

---

### GAP 4: No Experiment Flag Mechanism 🔴 High Priority (v1_0)

**Python**: `TransportFormat` accepts an `experiments: set[str]` parameter for gating experimental v1_0 features:
```python
class TransportFormat(BaseModel):
    base_version: Literal["v1.0"] = "v1.0"
    experiments: Set[str] = Field(default_factory=set)  # e.g., {"advanced_component"}
    
def get_config(self, ...):
    ...
    # Only include experimental message types if feature-gated
```

**.NET**: No mechanism for enabling/disabling experimental features. All schemas and catalogs are loaded uniformly.

**Suggested pattern**:
```csharp
public sealed class A2uiOptions
{
    public Set<string> Experiments { get; } = new();
    public bool AllowUnknownComponents { get; set; } = false;
}

// A2uiSchemaManager constructor accepts A2uiOptions
public A2uiSchemaManager(A2uiVersion version, IInferenceStrategy strategy, A2uiOptions? options = null)
```

---

### GAP 5: No Decompiler Support 🟡 Medium Priority

**Python**: `TransportParser.decompile()` converts structured payloads back to tagged format strings for LLM prompting.

**.NET**: Parsing is one-way only (tagged string → parsed objects). No reverse operation.

**Impact**: The .NET SDK currently relies on inline catalog instructions as the prompt format, not decompiled tagged format. This is **not a blocking gap** but would be useful if agents need to reconstruct tagged payloads for debugging or re-prompting.

---

### GAP 6: Parser Abstraction 🟢 Low Priority

**Python**: Conceptually separates concerns:
- `BlockLexer` - finds A2UI blocks in text
- `Parser` base class + `TransportParser` (extends) - parses individual messages
- `TransportParser` handles transport-level concerns (versioning, message typing, unwrapping)

**.NET**: Parser logic is monolithic in `A2uiResponseParser`:
- Block finding (`BlockPattern` regex)
- String sanitization (`SanitizeJsonString`)
- JSON parsing (`PayloadFixer.ParseAndFix`)
- Validation (`validator?.Validate(json)`)

**Observation**: The .NET implementation is actually cleaner here - it uses a single static class with clear separation of concerns between `A2uiResponseParser`, `PayloadFixer`, and streaming parsers. Python's approach of separate lexer/parser classes is more complex than needed for the current scope. **No change recommended.**

---

### GAP 7: Auto allowMissingRoot Detection 🟡 Medium Priority

**Python**: `TransportFormat.get_config()` automatically enables `allow_missing_root` when no `createSurface` message is present (incremental update detection):
```python
# In get_config:
if not has_create_surface_message:
    config["allow_missing_root"] = True  # Auto-detect for incremental updates
```

**.NET**: Relies on caller to set the flag. No auto-detection in `A2uiValidator`.

**Suggested fix**: Add auto-detection to `A2uiValidator.Validate()`:
```csharp
public void Validate(JsonNode node, ...){
    var messages = /* ... */;
    var hasCreateSurface = messages.Any(m => m is JsonObject obj && HasCreateSurface(obj));
    
    // Auto-enable if no createSurface present (incremental update)
    var effectiveAllowMissingRoot = !hasCreateSurface;
    // ... rest of validation
}
```

---

## Alignment Recommendations by Priority

| Priority | Change | Impact | Complexity | .NET Idiomatic? |
|----------|--------|--------|------------|-----------------|
| 🔴 P0 | Add v1_0 schema support | Spec compliance | Medium | Yes - embedded resources + enum extension |
| 🔴 P0 | Add experiment flag mechanism | v1_0 feature gating | Low | Yes - options pattern |
| 🟡 P1 | ValidationConfig presets | Architecture alignment | Low | Yes - standard .NET config pattern |
| 🟡 P1 | Typed exception classes | Standard .NET pattern | Medium | Yes - follows FXCop guidelines |
| 🟡 P2 | Auto allowMissingRoot detection | Python alignment + UX | Low | Yes - defensive programming |
| 🟢 P3 | Decompiler support | Python feature parity | Medium | Optional benefit |

---

## Items NOT to Change (Good as Is)

1. **Immutability choice**: .NET uses `struct` for `A2uiCatalog` which provides value semantics and immutability guarantees. Python uses mutable classes. The .NET choice is better here.

2. **Builder pattern on A2uiAgentBuilder**: Matches standard .NET builder patterns (e.g., `DbContextOptionsBuilder`, `WebHostBuilder`). Python's equivalent is more verbose kwargs-based construction.

3. **`record` type for CatalogConfig**: Standard .NET immutability pattern. Python uses Pydantic dataclass (different approach, same goal).

4. **Strategy pattern (IInferenceStrategy)**: Follows .NET conventions well. No need to split into separate parser/prompt classes like Python does.

5. **Func-based lazy resolution** on `SendA2uiToClientToolset`: Matches .NET patterns for lazy/eager resolution tradeoffs (`Lazy<T>`, `Func<T>`).

---

## v1_0 Schema Files Available in Submodule

```
A2UI/specification/v1_0/json/
├── server_to_client.json      # Main schema (includes CallFunctionMessage, ActionResponseMessage)
├── client_to_server.json      # Client → server messages
├── common_types.json          # CallId, FunctionCall, ToolRef
├── catalog_definition.json    # Catalog definition schema
├── client_capabilities.json   # Client capabilities
├── server_capabilities.json   # Server capabilities
└── sample.json                # Example payload

A2UI/specification/v1_0/catalogs/basic/
└── catalog.json               # Basic catalog (updated for v1_0)
```

---

## Conclusion

The .NET SDK is architecturally sound and follows .NET conventions well. The most critical gap to close is **v1_0 schema support** which is a spec compliance issue. The second most important improvements are **ValidationConfig presets** and **typed exceptions** which align with both Python architecture AND standard .NET patterns (double win).

No changes should be made that violate .NET conventions for the sake of Python alignment. The current Strategy pattern, Builder pattern, record types, and `Func<T>`-based lazy resolution are all idiomatic .NET and don't need to change.
