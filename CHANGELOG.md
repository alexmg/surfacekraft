# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html). Automated release entries are managed by [release-please](https://github.com/googleapis/release-please).

## [0.1.0-preview.2](https://github.com/alexmg/surfacekraft/compare/v0.1.0-preview.1...v0.1.0-preview.2) (2026-12-21)


### ⚠ BREAKING CHANGES

* rebrand A2UI.NET to Surfacekraft (Surfacekraft.A2ui.*)

### Features

* add A2uiAgentBuilder ([52bf4e2](https://github.com/alexmg/surfacekraft/commit/52bf4e29fd183157ad8d2293e44708239af27ad0))
* add v1_0 schema support ([25030b4](https://github.com/alexmg/surfacekraft/commit/25030b4bd88a1718e71e690c49dd46b4463f75b9))
* add YAML conformance runners and align parity behavior ([1590ca9](https://github.com/alexmg/surfacekraft/commit/1590ca9fad5c8a0a5622053ca4576271988c0b8d))
* **agent-sdk:** add structured logging, OpenTelemetry diagnostics, and playground wiring ([6d06483](https://github.com/alexmg/surfacekraft/commit/6d064831015571cdc7a96586458b355feaf6b1e4))
* **agent-sdk:** implement upstream Component Macros transformer and expansion ([ebc27c2](https://github.com/alexmg/surfacekraft/commit/ebc27c2e9e7247dc4a94dc8f2b3dadc3c211722e)), closes [#3](https://github.com/alexmg/surfacekraft/issues/3)
* **agent-sdk:** implement upstream Fluent Component Builder API ([b34f2f1](https://github.com/alexmg/surfacekraft/commit/b34f2f18fd2422c0f0eb19aa05376370525af21e)), closes [#4](https://github.com/alexmg/surfacekraft/issues/4)
* **agent-sdk:** implement upstream v1.0 changes ([5bc94cd](https://github.com/alexmg/surfacekraft/commit/5bc94cd7968917f49ecc210ceeb03bdd66d3b1f3))
* **agentsdk:** align A2UI spec updates and conformance behavior ([eaa75f5](https://github.com/alexmg/surfacekraft/commit/eaa75f56f3fd9922e3ad6c3374ea94cbecd126ef))
* **agentsdk:** implement A2uiStreamParser streaming parser ([af2fd15](https://github.com/alexmg/surfacekraft/commit/af2fd151d10dcc38d1419f5f97806a34cb2792be))
* **agentsdk:** implement A2uiTemplateManager ([48e2e2b](https://github.com/alexmg/surfacekraft/commit/48e2e2b48c246418ac1c5451fbf38278a0e4bafe))
* **agentsdk:** implement A2uiTemplateManager ([805f5ca](https://github.com/alexmg/surfacekraft/commit/805f5ca3608446c7104662ccfa0480c3c0a45189))
* **agentsdk:** implement event converters ([77fadc6](https://github.com/alexmg/surfacekraft/commit/77fadc646d8dc2bf987e7e3f3c81fe22113858fb))
* **agentsdk:** implement part converters ([268b7a2](https://github.com/alexmg/surfacekraft/commit/268b7a2cc92338a8b9bcf8c12633de84a0bfefe1))
* **agui,playground:** surface model reasoning updates across AG-UI host and Playground UI ([4c2d4d7](https://github.com/alexmg/surfacekraft/commit/4c2d4d78120aabe36bcd7e116ab5a7775e525472))
* **brand:** adopt Mitered S brand mark across site, Playground, and NuGet icon ([c9f0687](https://github.com/alexmg/surfacekraft/commit/c9f068799cf7ecd28fdc75088e526927deb5ec3f))
* **demo:** add travel agent sample ([76879e4](https://github.com/alexmg/surfacekraft/commit/76879e465061271da363fc78c09ec5e063f3986e))
* extend A2uiAgentBuilder to mirror schema manager options ([cf97281](https://github.com/alexmg/surfacekraft/commit/cf972815faa87b01e5216595fe8d0cc4c1b14c76))
* **hosting:** extract A2UI.Extensions.AI, A2UI.Hosting.AGUI, and A2UI.Hosting.CopilotKit ([be574d0](https://github.com/alexmg/surfacekraft/commit/be574d00bc6144ce3245a67463aa75098fb63b13)), closes [#6](https://github.com/alexmg/surfacekraft/issues/6)
* **packaging:** prepare net10.0 A2ui.* NuGet packages, GitHub Packages CI/CD, and AG-UI envelope options ([#18](https://github.com/alexmg/surfacekraft/issues/18)) ([ce55c70](https://github.com/alexmg/surfacekraft/commit/ce55c7014a041624fc9113285bb7a99ef4daff43))
* **playground:** add .NET showcase inspectors and C# builder tab ([79d2e90](https://github.com/alexmg/surfacekraft/commit/79d2e90d1329fa74a0e3d6aede556f6b88786aa8))
* **playground:** add custom GraphView A2UI component ([e957841](https://github.com/alexmg/surfacekraft/commit/e9578415ab3ac8da7ac9741faa5925eef813a752))
* **playground:** add modal, disclosure, and pane reveal transitions ([2e4363a](https://github.com/alexmg/surfacekraft/commit/2e4363ae26cf3fbff8c89eab5985af652e7f21eb))
* **playground:** add README showcase prompts to composer ([ee3483b](https://github.com/alexmg/surfacekraft/commit/ee3483bea39aac2cd6f83bb88f0da8fb935260bf))
* **playground:** add static hosting, update tests, and remove CopilotKit submodule ([f269934](https://github.com/alexmg/surfacekraft/commit/f269934b4c943f6a5cdb0afdf6fdcdcc093e3067))
* **playground:** add switchable Roslyn CodeLens MCP catalog and solution switching ([#13](https://github.com/alexmg/surfacekraft/issues/13)) ([2eb3850](https://github.com/alexmg/surfacekraft/commit/2eb3850ecd85f0d38241a9fce184f11bccd6504f))
* **playground:** add user-configurable MCP server support ([f6ffcc2](https://github.com/alexmg/surfacekraft/commit/f6ffcc2d7ac2e83ce0f29dd3b87eee8955235caf))
* **playground:** decouple hardcoded models, prompts, and .NET onboarding ([69e1aa6](https://github.com/alexmg/surfacekraft/commit/69e1aa6224df3faefe105c6bbf935e7bcaea2f6c))
* **playground:** display per-span A2uiDiagnostics timings and Aspire trace links ([#15](https://github.com/alexmg/surfacekraft/issues/15)) ([37e6f39](https://github.com/alexmg/surfacekraft/commit/37e6f39b6870a8397e9718881346ffc9385e6dc7))
* **playground:** expose strict vs. repair/fallback validation toggle ([#17](https://github.com/alexmg/surfacekraft/issues/17)) ([2f927db](https://github.com/alexmg/surfacekraft/commit/2f927dbb43c894423746763a6a9e6a6add024576))
* **playground:** harmonize Playground with Obsidian Signal Compiler Workbench design ([6b00b35](https://github.com/alexmg/surfacekraft/commit/6b00b35330e3cb38700d5fd153d9b5a91ad10dfe))
* **playground:** migrate to Glider MCP, native A2UI engine, and harden Express/DirectJson ([f2aea5b](https://github.com/alexmg/surfacekraft/commit/f2aea5b4c959226d147235113baac941ce884b14))
* **playground:** polish MCP/provider drawers, Monitor tab, highlighting toggle, New chat, and surface width ([fade555](https://github.com/alexmg/surfacekraft/commit/fade555b32c8f015a238122406048fb753a9cf79))
* **playground:** polish UI/UX and default to UI Playground catalog ([8cd0402](https://github.com/alexmg/surfacekraft/commit/8cd040299bae0f143c035989ded60a573468f12d))
* **playground:** support multi-provider models, Responses API mode, and docs ([e480d60](https://github.com/alexmg/surfacekraft/commit/e480d60b4423ea90120f46bd4460e8f9a3d98f98))
* **playground:** use indeterminate progress for code analyzer tool execution ([4ad93db](https://github.com/alexmg/surfacekraft/commit/4ad93db71a9dad6d312d634febaadb9f7f160d17))
* **samples:** add .NET Aspire AppHost with turnkey OpenTelemetry dashboard wiring ([37d4db7](https://github.com/alexmg/surfacekraft/commit/37d4db727be6735d5291ea2a7a2f932afed232ae)), closes [#9](https://github.com/alexmg/surfacekraft/issues/9)
* **samples:** add CopilotKit A2UI Playground .NET backend via MAF AG-UI ([641d5c1](https://github.com/alexmg/surfacekraft/commit/641d5c1da9ddca1c60c531f2c36ab3d4cde93031))
* **samples:** add progressive getting-started sample applications ([c608de1](https://github.com/alexmg/surfacekraft/commit/c608de1c08500a305518a42b23bdfe2c7777cea0))
* **samples:** fork playground frontend into samples/client/playground ([a2de8e4](https://github.com/alexmg/surfacekraft/commit/a2de8e45243e696b3fbb15fb9ccda1be79f74976))
* **sdk:** auto allowMissingRoot detection and decompiler support ([65a5638](https://github.com/alexmg/surfacekraft/commit/65a5638cd53b929e8086fc8f29ccbb3b830682ee))
* **site:** add consistent syntax highlighting across landing page code snippets ([11e44ff](https://github.com/alexmg/surfacekraft/commit/11e44ff19a2d650e4e0f29d3f6fa30d76aab461d))
* **site:** implement Obsidian Signal Compiler Workbench design ([ae79292](https://github.com/alexmg/surfacekraft/commit/ae79292278771ff95d6465bf968c305213e6af9a))
* **site:** redesign public site in Surface in Development theme ([2442076](https://github.com/alexmg/surfacekraft/commit/2442076e4ce6447efae22cb3d66abdfbe2e62deb))
* **site:** Signal Atlas public landing page and documentation site ([#21](https://github.com/alexmg/surfacekraft/issues/21)) ([27643eb](https://github.com/alexmg/surfacekraft/commit/27643eb63f8126d739691f2e14fff3aa57a32e1c))
* **skill:** add A2UI upstream update workflow ([27a1190](https://github.com/alexmg/surfacekraft/commit/27a11905b13b45d4cd0bdfc28391cc5f7e7e203c))
* **source-generator:** add Roslyn incremental source generator for A2UI catalogs ([1a6ab89](https://github.com/alexmg/surfacekraft/commit/1a6ab89edcf1b23e64572ee9156fe0d3cae2f1d4))
* unify Playground, favicon, and NuGet package icon ([54d44dd](https://github.com/alexmg/surfacekraft/commit/54d44dd00e715e50deff0c121453a197a37c7823))
* update A2UI submodule; fix v1.0 schema rename and add accessibility conformance harness ([#2](https://github.com/alexmg/surfacekraft/issues/2)) ([cb4f41b](https://github.com/alexmg/surfacekraft/commit/cb4f41ba96f892efd60d18b8da46579e415bfde8))
* update icon in site and playground ([9252ade](https://github.com/alexmg/surfacekraft/commit/9252adefc6d920a71a62ee64e266aa9e9a1da14f))
* ValidationConfig and typed exceptions ([3374b92](https://github.com/alexmg/surfacekraft/commit/3374b92b09e5e7c795a6c96f9db72a4caf3f9a54))
* working sample apps ([277cc05](https://github.com/alexmg/surfacekraft/commit/277cc050f907af19e4a8bbf2e5951ce94aec189a))


### Bug Fixes

* **agentsdk:** implement Gap 5 MIME alignment ([f59e50f](https://github.com/alexmg/surfacekraft/commit/f59e50ffdbc113b7277297fca0c4292ecba633a4))
* **hosting:** bound request body reads on stop endpoints ([f905f8d](https://github.com/alexmg/surfacekraft/commit/f905f8d3199a4a4f0ee197f98708e8a42e37dab3))
* minor code quality issues ([3e385e9](https://github.com/alexmg/surfacekraft/commit/3e385e9a5325f7f0a34f32da9d7fcbd187a804a3))
* **playground:** initialize CatalogService in hosted service before ApplicationStarted ([0d2f2bc](https://github.com/alexmg/surfacekraft/commit/0d2f2bccd126483691775c4c852d7d6837dff7dc))
* **playground:** keep proxy development-only ([9a7f229](https://github.com/alexmg/surfacekraft/commit/9a7f229926abf0f12721605340519729f2aec52f))
* **playground:** resolve deprecated TypeScript APIs in ClientApp ([8d899cc](https://github.com/alexmg/surfacekraft/commit/8d899cce594443ea173c08cf1b0ed21a8ca5c385))
* **playground:** serialize GliderMcpService shutdown and clean up AspireAppHostTests ([3997ecd](https://github.com/alexmg/surfacekraft/commit/3997ecde57c5ca55bd8b4337e6d9308a5f249db2))
* **playground:** upgrade Next.js from 16.4.1 to 16.4.6 for security advisory ([9465d54](https://github.com/alexmg/surfacekraft/commit/9465d54b75022334c441781c1ef2b03ba509726a))
* **sample:** use local agent sessions ([d59bab5](https://github.com/alexmg/surfacekraft/commit/d59bab53de6172ee7ae07db21bb236bfb4b3e9f6))
* **sdk:** sync A2ui.AgentSdk with upstream A2UI conformance and normalize A2a/AgUi casing ([#22](https://github.com/alexmg/surfacekraft/issues/22)) ([fe72a4f](https://github.com/alexmg/surfacekraft/commit/fe72a4f9a2d00e954795b0240f45db2f4e6427d2))
* **site:** decouple workbench code views from pipeline stages and clarify progression ([f225377](https://github.com/alexmg/surfacekraft/commit/f225377d9a3359285138f4a647d041bf74ff2b24))
* update tests to work with latest conformence ([af17975](https://github.com/alexmg/surfacekraft/commit/af179756eb10a4bf899999157a128ef25d97da3c))


### Performance Improvements

* **site:** eliminate webfont swap flash across landing and docs navigation ([ad71fce](https://github.com/alexmg/surfacekraft/commit/ad71fceb73cb5be1094c4d1eeb19b7304f5cfe11))


### Code Refactoring

* rebrand A2UI.NET to Surfacekraft (Surfacekraft.A2ui.*) ([b82d37d](https://github.com/alexmg/surfacekraft/commit/b82d37db5c54c111576ff6c35a493090243ff82c))

## [0.1.0-preview.1](https://github.com/alexmg/surfacekraft/releases/tag/v0.1.0-preview.1) (2026-12-08)

Initial preview release of **Surfacekraft** (`Surfacekraft.A2ui.*`), the .NET 10 SDK, middleware, hosting suite, and Roslyn source generator for the A2UI generative UI protocol (`v0.8`, `v0.9`, `v0.9.1`, and `v1.0`).

### Packages

- `Surfacekraft.A2ui.AgentSdk` — Core A2UI protocol SDK, catalog loading, Express DSL & DirectJson compilers/decompilers, streaming parser, schema validation, fluent C# builders, macros, skills, v1.0 RPC, and OpenTelemetry diagnostics.
- `Surfacekraft.A2ui.AgentSdk.A2a` — Agent-to-Agent (A2A) extension advertisement, version negotiation, and `A2uiDataPart` helpers.
- `Surfacekraft.A2ui.AgentSdk.AgentFramework` — `A2uiAgentBuilder`, `SendA2uiToClientToolset`, `A2uiSubagentMap`, and event/part converters.
- `Surfacekraft.A2ui.Extensions.AI` — `Microsoft.Extensions.AI` (`IChatClient`) `UseA2ui` delegating middleware with validation retries and Express-to-DirectJson fallback.
- `Surfacekraft.A2ui.Hosting.AgUi` — ASP.NET Core AG-UI progressive surface streaming (`A2uiAguiAgent`, `A2uiSurfaceEmitter`, `MapA2uiExpressEndpoint`) and configurable `OperationsPropertyName`.
- `Surfacekraft.A2ui.Hosting.CopilotKit` — CopilotKit Runtime v2 companion endpoints (`MapCopilotKitRuntimeEndpoints`) and `generative-ui-surface` envelope helpers.
- `Surfacekraft.A2ui.SourceGenerator` — Incremental Roslyn C# source generator emitting strongly-typed catalog builders, models, enums, and functions at compile time.
