# Surfacekraft.IntelligentUi.Hosting.AgUi

ASP.NET Core AG-UI hosting for Open Intelligent UI (`open-generative-ui` / `generateSandboxedUi`), building on `Surfacekraft.IntelligentUi` and `Surfacekraft.A2ui.Hosting.AgUi`.

## Highlights

- `IntelligentUiWidgetAguiAgent` — Streams `open-generative-ui` `ACTIVITY_SNAPSHOT` / `ACTIVITY_DELTA` events backed by `IntelligentUiChatClient`.
- `IntelligentUiAguiAgent` — Hybrid multi-rail AG-UI agent composing plain text, A2UI (`A2uiAguiAgent`), and Intelligent UI widgets via `IPresentationRouter`.
- `IntelligentUiSurfaceEmitter` — Maps transport-neutral `IntelligentUiDelta` and `IntelligentUiPayload` values into AG-UI events.
- `AddIntelligentUiHosting()` — Registers AG-UI server hosting and `ActiveRunRegistry`.
