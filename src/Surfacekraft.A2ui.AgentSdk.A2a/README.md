# Surfacekraft.A2ui.AgentSdk.A2a

Agent-to-Agent (**A2A**) protocol extension negotiation and transport part helpers for **Surfacekraft**.

## Features

- **`A2uiA2a.CreateA2uiPart` / `IsA2uiPart`:** Wraps and detects A2UI JSON payloads as `A2uiDataPart` instances with version-appropriate MIME metadata (`application/a2ui+json` for `v0.9.1+` and `application/json+a2ui` for legacy `v0.8`/`v0.9`).
- **Extension Advertisement & Negotiation:** Builds `A2uiAgentExtension` descriptors (`GetA2uiAgentExtension`) and negotiates the highest mutually supported protocol version (`TryActivate`, `TryActivateVersion`, `SelectNewest`).
- **Lightweight:** Depends only on `Surfacekraft.A2ui.AgentSdk`; targets `net10.0`.

## Quick Start

```csharp
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.A2a;
using Surfacekraft.A2ui.AgentSdk.Core;

A2uiAgentExtension extension = A2uiA2a.GetA2uiAgentExtension(
    A2uiVersion.V10,
    acceptsInlineCatalogs: false,
    supportedCatalogIds: ["https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"]);

var part = A2uiA2a.CreateA2uiPart(
    new JsonObject { ["version"] = "1.0" },
    A2uiVersion.V10);
```
