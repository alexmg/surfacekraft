# 02 — Fluent Builders (Offline C# UI & Validation)

Author A2UI v1.0 component trees directly in strongly-typed C# without calling an LLM.

## What it demonstrates

- Building a nested profile settings card with `Surfacekraft.A2ui.AgentSdk.Builder.V10` (`Card`, `Column`, `Text`, `TextField`, `ChoicePicker`, `Button`, `DataBinding`, `FormatString`, `CheckRule`, `Required`, `A2uiAction.FromEvent`)
- Flattening the tree with `ComponentTreeFlattener.Flatten(...)`
- Wrapping into `CreateSurfaceMessage`, `UpdateComponentsMessage`, and `UpdateDataModelMessage`
- Validating with `catalog.Validator.Validate(...)`
- Round-tripping the flattened `root` component via `BasicCatalogV10.FromJson(...)`
- Catching `A2uiValidationError` on a missing required field during `BasicCatalogV10.FromJson(...)`

## Run

```powershell
dotnet run --project samples/getting-started/02-FluentBuilders/02-FluentBuilders.csproj
```
