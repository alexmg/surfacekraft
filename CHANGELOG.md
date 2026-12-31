# Changelog

## [0.2.0-preview.1](https://github.com/alexmg/surfacekraft/compare/v0.1.0-preview.1...v0.2.0-preview.1) (2026-12-31)


### ⚠ BREAKING CHANGES

* unify Open Intelligent UI and MCP Apps across the Surfacekraft SDK ([#35](https://github.com/alexmg/surfacekraft/issues/35))

### ✨ Features

* add Open Intelligent UI, MCP Apps support, and Playground workbench updates ([#33](https://github.com/alexmg/surfacekraft/issues/33)) ([6d16d36](https://github.com/alexmg/surfacekraft/commit/6d16d36f164e984cf7da634fe2d069671fc4923d))
* **apphost:** auto-open Playground, clarify dashboard URL, and upgrade Aspire to 17.0.2 ([#32](https://github.com/alexmg/surfacekraft/issues/32)) ([c058b0f](https://github.com/alexmg/surfacekraft/commit/c058b0f3f702c628a94df8d676e8eb3461df7c53))
* **mcp-apps:** replace Weather demo with Feature Flag & Rollout Console ([#34](https://github.com/alexmg/surfacekraft/issues/34)) ([c1cd4fb](https://github.com/alexmg/surfacekraft/commit/c1cd4fbdd406be50b84902d5be45ede331546798))
* **playground:** format and highlight Intelligent UI and MCP Apps code views ([#40](https://github.com/alexmg/surfacekraft/issues/40)) ([a3c7633](https://github.com/alexmg/surfacekraft/commit/a3c7633e0b4362d66afc8a027b9a7efaa7a595e6))
* unify Open Intelligent UI and MCP Apps across the Surfacekraft SDK ([#35](https://github.com/alexmg/surfacekraft/issues/35)) ([f43690f](https://github.com/alexmg/surfacekraft/commit/f43690f186d4ca8a4f973a38d5ebdfd7f79f066f))


### 🐛 Bug Fixes

* **mcp-apps:** emit host-context-changed when host style tokens change ([#39](https://github.com/alexmg/surfacekraft/issues/39)) ([9ed4d2c](https://github.com/alexmg/surfacekraft/commit/9ed4d2c3426e18d93cc477becfdc4daad32d907f))
* **site:** align docs site with A2UI, Open Intelligent UI, and MCP Apps ([#38](https://github.com/alexmg/surfacekraft/issues/38)) ([746a492](https://github.com/alexmg/surfacekraft/commit/746a49284235668a0a1cbfbeacc4ed9b31c139e4))
* **site:** rewrite relative repo doc links to GitHub URLs ([#30](https://github.com/alexmg/surfacekraft/issues/30)) ([38c2bc7](https://github.com/alexmg/surfacekraft/commit/38c2bc717bb8545c06a05f2cb1b577f2bee63552))


### Build System

* clean up MSBuild config, add GitHubActionsTestLogger, and gate release-please CI ([#36](https://github.com/alexmg/surfacekraft/issues/36)) ([7e98d65](https://github.com/alexmg/surfacekraft/commit/7e98d6549a6d99f1b228312042368ccb49401429))

## [0.1.0-preview.1](https://github.com/alexmg/surfacekraft/compare/v0.1.0-preview.0...v0.1.0-preview.1) (2026-12-21)


### ✨ Features

* add A2uiAgentBuilder ([b556b76](https://github.com/alexmg/surfacekraft/commit/b556b764b617a6ff498a183a10c3c81a96452fe0))
* add v1_0 schema support ([e486ba6](https://github.com/alexmg/surfacekraft/commit/e486ba6dc7b91a8de06849a6b6c51a733cd6a5f6))
* add YAML conformance runners and align parity behavior ([2adaa65](https://github.com/alexmg/surfacekraft/commit/2adaa653e838f54ba654fa320e5d37c306997530))
* **agent-sdk:** add structured logging, OpenTelemetry diagnostics, and playground wiring ([585c1dd](https://github.com/alexmg/surfacekraft/commit/585c1dd1c94542d25598a98159d9c4618b1b4952))
* **agent-sdk:** implement upstream Component Macros transformer and expansion ([86b4db8](https://github.com/alexmg/surfacekraft/commit/86b4db80c738d4aacb955697d1d1ec6910ce8d5e)), closes [#3](https://github.com/alexmg/surfacekraft/issues/3)
* **agent-sdk:** implement upstream Fluent Component Builder API ([f1c237e](https://github.com/alexmg/surfacekraft/commit/f1c237e88f48db29bc852189478ab65e49cc240c)), closes [#4](https://github.com/alexmg/surfacekraft/issues/4)
* **agent-sdk:** implement upstream v1.0 changes ([c7b0a27](https://github.com/alexmg/surfacekraft/commit/c7b0a27ceeda63dc23ccc9bab994839e5161c748))
* **agentsdk:** align A2UI spec updates and conformance behavior ([34c3606](https://github.com/alexmg/surfacekraft/commit/34c36067f6ce5ac05e6dbb2d64f07ccd734a86db))
* **agentsdk:** implement A2uiStreamParser streaming parser ([59d1f7f](https://github.com/alexmg/surfacekraft/commit/59d1f7f0a1d26021bc7912c6db8ff18d9c56332f))
* **agentsdk:** implement A2uiTemplateManager ([d673ec2](https://github.com/alexmg/surfacekraft/commit/d673ec204cd6e91b0e0d6187504de1a5d8b6364d))
* **agentsdk:** implement event converters ([c9d59a2](https://github.com/alexmg/surfacekraft/commit/c9d59a2ecd7aec51507d3984735fb27f08edf54d))
* **agentsdk:** implement part converters ([c138243](https://github.com/alexmg/surfacekraft/commit/c138243332f970a846fb607c84d276a8bfb2429a))
* **agui,playground:** surface model reasoning updates across AG-UI host and Playground UI ([1e6541a](https://github.com/alexmg/surfacekraft/commit/1e6541a0c592b201f490a82d90ccb07f521551c1))
* **brand:** adopt Mitered S brand mark across site, Playground, and NuGet icon ([0253837](https://github.com/alexmg/surfacekraft/commit/025383729d7ab5b490a3b19b9a93651cfe3b205b))
* **demo:** add travel agent sample ([57a3aa0](https://github.com/alexmg/surfacekraft/commit/57a3aa0eba5861cbb34ae8f28b9a171f15cacddb))
* extend A2uiAgentBuilder to mirror schema manager options ([c0d1e0c](https://github.com/alexmg/surfacekraft/commit/c0d1e0c0c2f18ec3ba1a77c7324428bc45579c6f))
* **hosting:** extract A2UI.Extensions.AI, A2UI.Hosting.AGUI, and A2UI.Hosting.CopilotKit ([7292964](https://github.com/alexmg/surfacekraft/commit/7292964b088bd75fbee5c32a3aa5c6fd6d107028)), closes [#6](https://github.com/alexmg/surfacekraft/issues/6)
* **packaging:** prepare net10.0 A2ui.* NuGet packages, GitHub Packages CI/CD, and AG-UI envelope options ([#18](https://github.com/alexmg/surfacekraft/issues/18)) ([efd2fcb](https://github.com/alexmg/surfacekraft/commit/efd2fcb53f1ab85926097a20346eb5d2f9c15713))
* **playground:** add .NET showcase inspectors and C# builder tab ([a785d5f](https://github.com/alexmg/surfacekraft/commit/a785d5f6f3951974a2bd7df0965e9cc017aecf72))
* **playground:** add custom GraphView A2UI component ([dad9643](https://github.com/alexmg/surfacekraft/commit/dad9643717c0e79d6b9a731e99578e0328951f40))
* **playground:** add modal, disclosure, and pane reveal transitions ([d645514](https://github.com/alexmg/surfacekraft/commit/d645514d0fcd357b133957db1af48e5bfc1f66fb))
* **playground:** add README showcase prompts to composer ([78ca642](https://github.com/alexmg/surfacekraft/commit/78ca642a6d897d410b9103af1cec498a0e83f384))
* **playground:** add static hosting, update tests, and remove CopilotKit submodule ([09766b3](https://github.com/alexmg/surfacekraft/commit/09766b3f96f1726464d1b7cb6905dfc14a9dbd91))
* **playground:** add switchable Roslyn CodeLens MCP catalog and solution switching ([#13](https://github.com/alexmg/surfacekraft/issues/13)) ([8d6e5f7](https://github.com/alexmg/surfacekraft/commit/8d6e5f7c2cc7291d3b4f7d41327d3d1fc219028e))
* **playground:** add user-configurable MCP server support ([45405ca](https://github.com/alexmg/surfacekraft/commit/45405ca3fa2cadda8fd22058d6c34cb8772107b8))
* **playground:** decouple hardcoded models, prompts, and .NET onboarding ([2d4fbab](https://github.com/alexmg/surfacekraft/commit/2d4fbab0bd7ba04b0df6988fa97661e8eba27287))
* **playground:** display per-span A2uiDiagnostics timings and Aspire trace links ([#15](https://github.com/alexmg/surfacekraft/issues/15)) ([0e7b7c5](https://github.com/alexmg/surfacekraft/commit/0e7b7c5fefcebfa39018931aecbcddb3dc533fd4))
* **playground:** expose strict vs. repair/fallback validation toggle ([#17](https://github.com/alexmg/surfacekraft/issues/17)) ([93be95d](https://github.com/alexmg/surfacekraft/commit/93be95d74b0593139b85167d5eaf7009b430da41))
* **playground:** harmonize Playground with Obsidian Signal Compiler Workbench design ([cbe039b](https://github.com/alexmg/surfacekraft/commit/cbe039b1a0e60f4ab9c4edeef62709847da227bd))
* **playground:** migrate to Glider MCP, native A2UI engine, and harden Express/DirectJson ([12151a3](https://github.com/alexmg/surfacekraft/commit/12151a30b8acc26c3f36fc343451632e09c67ab3))
* **playground:** polish MCP/provider drawers, Monitor tab, highlighting toggle, New chat, and surface width ([fed4635](https://github.com/alexmg/surfacekraft/commit/fed4635b21689ef1cd9ace75eb03458e60c43a2e))
* **playground:** polish UI/UX and default to UI Playground catalog ([e01012b](https://github.com/alexmg/surfacekraft/commit/e01012bd304d28c36bc4bd4080f8c502b61fb2b5))
* **playground:** support multi-provider models, Responses API mode, and docs ([7e846b9](https://github.com/alexmg/surfacekraft/commit/7e846b9cbaf8a4ea3860b30c009cf8874414b3b3))
* **playground:** use indeterminate progress for code analyzer tool execution ([467fc8b](https://github.com/alexmg/surfacekraft/commit/467fc8b4c48c56a4f0e3f189e8ccc4676bcf0fbc))
* **samples:** add .NET Aspire AppHost with turnkey OpenTelemetry dashboard wiring ([b495550](https://github.com/alexmg/surfacekraft/commit/b495550a00a8bd6cfa3f27172982d3ea8a2c3a16)), closes [#9](https://github.com/alexmg/surfacekraft/issues/9)
* **samples:** add CopilotKit A2UI Playground .NET backend via MAF AG-UI ([343dd59](https://github.com/alexmg/surfacekraft/commit/343dd59d02799ffea72265023976088e802e6e73))
* **samples:** add progressive getting-started sample applications ([e77621e](https://github.com/alexmg/surfacekraft/commit/e77621e8c80b55a6aaae2b46fa6b82ee573995d9))
* **samples:** fork playground frontend into samples/client/playground ([82b8b5b](https://github.com/alexmg/surfacekraft/commit/82b8b5b8bf80219698139b0ff0359b68ddb18aa3))
* **sdk:** auto allowMissingRoot detection and decompiler support ([afd188c](https://github.com/alexmg/surfacekraft/commit/afd188cd58b350b6cfc606eddede26ffdb10a6c6))
* **site:** add consistent syntax highlighting across landing page code snippets ([cd305f1](https://github.com/alexmg/surfacekraft/commit/cd305f1be321db41796f071a08d63606728ab584))
* **site:** implement Obsidian Signal Compiler Workbench design ([f7ceb5d](https://github.com/alexmg/surfacekraft/commit/f7ceb5d512ce8100f21f52047681aad2933aa65e))
* **site:** redesign public site in Surface in Development theme ([690340a](https://github.com/alexmg/surfacekraft/commit/690340a93e67d1ff184a5638a3452cac94275790))
* **site:** Signal Atlas public landing page and documentation site ([#21](https://github.com/alexmg/surfacekraft/issues/21)) ([2d7806e](https://github.com/alexmg/surfacekraft/commit/2d7806e720bb34d6f2a4a3174632c1c0206b3927))
* **skill:** add A2UI upstream update workflow ([310bf4e](https://github.com/alexmg/surfacekraft/commit/310bf4ebd302fb82ea6d3d1c28c8e00daa6d3492))
* **source-generator:** add Roslyn incremental source generator for A2UI catalogs ([55eba89](https://github.com/alexmg/surfacekraft/commit/55eba896b3b91a27c2255dc93c76457df3a80e5d))
* unify Playground, favicon, and NuGet package icon ([cf58028](https://github.com/alexmg/surfacekraft/commit/cf5802829fda13bfa6d15024f8a4a65a6fbde48c))
* update A2UI submodule; fix v1.0 schema rename and add accessibility conformance harness ([#2](https://github.com/alexmg/surfacekraft/issues/2)) ([90ed3fc](https://github.com/alexmg/surfacekraft/commit/90ed3fc309026d5922a667e43f7de41fc2e29be9))
* update icon in site and playground ([8fc2373](https://github.com/alexmg/surfacekraft/commit/8fc23737e8ebbee1f59d0a60008737b8451d61e0))
* ValidationConfig and typed exceptions ([6446747](https://github.com/alexmg/surfacekraft/commit/6446747c336fbd2d8bd3a103c3ad9b9648602245))
* working sample apps ([dc41605](https://github.com/alexmg/surfacekraft/commit/dc41605a12191704fa52570e98c222be4fff3854))


### 🐛 Bug Fixes

* **agentsdk:** implement Gap 5 MIME alignment ([fad0ab5](https://github.com/alexmg/surfacekraft/commit/fad0ab5c697d34eedba5694de4141026394cc798))
* **hosting:** bound request body reads on stop endpoints ([34d3163](https://github.com/alexmg/surfacekraft/commit/34d3163740e583432e6245c5a97792ca6f73df06))
* minor code quality issues ([642b0b8](https://github.com/alexmg/surfacekraft/commit/642b0b860af79c21c75d2ed406ab152d2559b20e))
* **playground:** initialize CatalogService in hosted service before ApplicationStarted ([2c04dae](https://github.com/alexmg/surfacekraft/commit/2c04daef0c1dc003302c775609d491bd31ce84bc))
* **playground:** keep proxy development-only ([24e8bfc](https://github.com/alexmg/surfacekraft/commit/24e8bfc61f106b8c953e544a54977740f9e7008f))
* **playground:** resolve deprecated TypeScript APIs in ClientApp ([3a1e374](https://github.com/alexmg/surfacekraft/commit/3a1e3748911e4525fc8f87fa1bd8c623255207ad))
* **playground:** serialize GliderMcpService shutdown and clean up AspireAppHostTests ([21c1e61](https://github.com/alexmg/surfacekraft/commit/21c1e61fb9cf0c5cb3eee52fbd9cd1808c6d3210))
* **playground:** upgrade Next.js from 16.4.1 to 16.4.6 for security advisory ([1aad881](https://github.com/alexmg/surfacekraft/commit/1aad8816c6678d08b7c4519d59d652cb253d3319))
* **sample:** use local agent sessions ([65d3f1b](https://github.com/alexmg/surfacekraft/commit/65d3f1b4d83da467337dbbb452594dce514ab0df))
* **sdk:** sync A2ui.AgentSdk with upstream A2UI conformance and normalize A2a/AgUi casing ([#22](https://github.com/alexmg/surfacekraft/issues/22)) ([2684468](https://github.com/alexmg/surfacekraft/commit/26844680b9d7becac4e054923ee3caeee93422df))
* **site:** decouple workbench code views from pipeline stages and clarify progression ([a8a2b1f](https://github.com/alexmg/surfacekraft/commit/a8a2b1f0bdbdecbd37496fb46305e972e1f4f80b))
* update tests to work with latest conformence ([07022a0](https://github.com/alexmg/surfacekraft/commit/07022a0c72c0ecd4ea1c7147e4efc3dc5c2fee20))


### ⚡ Performance Improvements

* **site:** eliminate webfont swap flash across landing and docs navigation ([437a613](https://github.com/alexmg/surfacekraft/commit/437a6134b433d84f17802ad89cba6fa8b700f0c5))

## Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html). Automated release entries are managed by [release-please](https://github.com/googleapis/release-please).
