---
name: update-a2ui-upstream
description: Synchronize this .NET Agent SDK with upstream A2UI changes. Use when updating the A2UI submodule, adopting new schemas or conformance requirements, or matching Python and TypeScript reference Agent SDK functionality.
---

# Update from upstream A2UI

Treat upstream conformance files and JSON Schemas as behavioral contracts. Use the Python and TypeScript Agent SDKs to discover intended capabilities and edge cases, then express that behavior through idiomatic .NET APIs and implementation patterns.

## 1. Update upstream first

From the repository root, run this before inspecting upstream files or editing the .NET implementation:

```powershell
./scripts/Update-A2uiSubmodule.ps1
```

Record the old and new submodule commits from the parent repository diff. Confirm `A2UI` is initialized at the remote-tracked commit and that its sparse checkout contains `conformance`, `specification`, and `agent_sdks`.

This step is complete when the submodule update succeeds and both commit IDs are known.

## 2. Inventory upstream changes

Diff the recorded commits inside `A2UI`. Account for every change under:

- `conformance`: added, removed, renamed, and modified suites, fixtures, cases, and expected results.
- `specification`: schema versions, message shapes, required fields, references, examples, and validation constraints.
- `agent_sdks`: public capabilities and observable behavior in both the Python and TypeScript implementations.

Search the .NET source and tests for the corresponding behavior. Build a working parity checklist that maps each upstream change to an existing .NET implementation and test, or to required work. Keep the checklist in the task output rather than adding a repository document unless the user requests one.

Conformance files and schemas take precedence when reference SDKs differ. Use the reference SDKs as implementation evidence, not as source code to translate.

This step is complete when every changed upstream contract and reference capability has a disposition.

## 3. Restore functional parity

Implement every missing capability exposed by either reference Agent SDK when it applies to the A2UI Agent SDK. Preserve the shared behavior while designing the C# surface around .NET conventions:

- PascalCase public APIs, nullable annotations, and strong types.
- `Task`, `ValueTask`, `IAsyncEnumerable<T>`, and `CancellationToken` for asynchronous or streaming work.
- Options, dependency injection, exceptions, and disposal patterns consistent with the existing project.
- `System.Text.Json` models and helpers already used by the codebase.

Prefer a cohesive .NET abstraction over parallel Python-shaped and TypeScript-shaped APIs. Reuse existing parsers, validators, schema loaders, converters, and version helpers. Avoid mechanical ports; derive behavior from contracts, inputs, outputs, and edge cases.

Update schema loading and version selection wherever new or changed JSON Schemas affect runtime behavior.

This step is complete when the .NET SDK provides the same applicable capabilities and observable outcomes without exposing foreign-language design conventions.

## 4. Make conformance exhaustive

Enumerate every upstream conformance suite and every case in it, not only changed files. Ensure the unit-test project discovers and executes each requirement.

For each case:

1. Map the upstream input and configuration without weakening them.
2. Exercise the public or closest stable internal .NET behavior.
3. Assert the complete expected result or expected error.
4. Include the upstream case name in test data or failure output so drift is diagnosable.

Add harness routing for new or moved suites and fixtures. Do not silently omit unknown operations, versions, assertions, or cases. A requirement that belongs to another A2UI role must still be explicitly accounted for by a test that establishes the SDK boundary; skipped tests and placeholder assertions do not constitute coverage.

Add focused unit tests for reference-SDK behavior that has no upstream conformance case, including version boundaries, invalid inputs, cancellation, and streaming chunk boundaries where applicable.

This step is complete when every upstream conformance case is automatically accounted for and all applicable cases assert real behavior.

## 5. Validate the synchronized repository

Run the complete solution tests:

```powershell
dotnet test ./a2ui-agent-dotnet.slnx
```

If failures expose upstream drift, fix the implementation or harness and rerun the full suite. Inspect the final parent-repository diff, including the `A2UI` gitlink, and remove only artifacts created by this update.

Finish only when:

- The submodule points at the intended upstream commit.
- Every conformance suite and case is accounted for by automated tests.
- Schema changes are consumed by the implementation where relevant.
- Python and TypeScript reference capabilities have been checked for parity.
- The full solution test run passes.
- The final report names the old and new upstream commits, summarizes behavior and test changes, and identifies any genuinely role-specific requirements separately.
