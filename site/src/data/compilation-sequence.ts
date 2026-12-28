export type PipelineStageId = 'expose' | 'bind' | 'hydrate';

export interface CompilationStage {
  id: PipelineStageId;
  step: string;
  op: string;
  label: string;
  summary: string;
  badgeLabel: string;
  cardBadge: string;
  cardCta: string;
  previewLog: string;
}

export type TokenKind = 'plain' | 'fn' | 'path' | 'comp' | 'str' | 'kw' | 'dim';

export interface CodeSpan {
  text: string;
  kind?: TokenKind;
}

export interface WireLine {
  stage: PipelineStageId | 'all';
  spans: CodeSpan[];
}

export const FAULT_SUMMARY =
  'Schema errors trigger an automatic corrective retry via IChatClient, with DirectJson fallback armed if Express fails.';

export const COMPILATION_STAGES: CompilationStage[] = [
  {
    id: 'expose',
    step: '01',
    op: 'createSurface',
    label: 'Expose · createSurface',
    summary:
      'createSurface opens the "release-readiness" surface and negotiates its catalog before data or components stream.',
    badgeLabel: 'STREAMING OP 01',
    cardBadge: 'OPEN',
    cardCta: 'Awaiting data & components…',
    previewLog: 'Stage 01 · surface "release-readiness" created — awaiting data model.',
  },
  {
    id: 'bind',
    step: '02',
    op: 'updateDataModel',
    label: 'Bind · updateDataModel',
    summary:
      'updateDataModel pushes typed values to $/build/package, $/build/target, and $/build/schemas pointers before components lock.',
    badgeLabel: 'BOUND $/build/*',
    cardBadge: 'BOUND',
    cardCta: 'Awaiting updateComponents…',
    previewLog: 'Stage 02 · bound 3 pointers under $/build/* — awaiting component graph.',
  },
  {
    id: 'hydrate',
    step: '03',
    op: 'updateComponents',
    label: 'Hydrate · updateComponents',
    summary:
      'updateComponents hydrates the Card, Badge, and Button graph. Switch renderers with 0 bytes changed on the server.',
    badgeLabel: 'SCHEMA VALID',
    cardBadge: 'READY',
    cardCta: 'Approve rollout',
    previewLog: 'Hydrated via A2UI STANDARD · switch skins or click Approve rollout.',
  },
];

export const AGENT_LINES: WireLine[] = [
  {
    stage: 'expose',
    spans: [
      { text: 'var ', kind: 'kw' },
      { text: 'generator = ', kind: 'plain' },
      { text: 'new ', kind: 'kw' },
      { text: 'A2uiGenerator', kind: 'comp' },
      { text: '([' },
    ],
  },
  {
    stage: 'expose',
    spans: [
      { text: '    ' },
      { text: 'BasicCatalog', kind: 'comp' },
      { text: '.' },
      { text: 'GetConfig', kind: 'fn' },
      { text: '(' },
      { text: 'A2uiVersion', kind: 'comp' },
      { text: '.V10)]);' },
    ],
  },
  { stage: 'all', spans: [{ text: '' }] },
  {
    stage: 'expose',
    spans: [
      { text: 'IChatClient ', kind: 'comp' },
      { text: 'client = ' },
      { text: 'new ', kind: 'kw' },
      { text: 'ChatClientBuilder', kind: 'comp' },
      { text: '(inner)' },
    ],
  },
  {
    stage: 'expose',
    spans: [
      { text: '    .' },
      { text: 'UseA2ui', kind: 'fn' },
      { text: '(' },
      { text: 'new ', kind: 'kw' },
      { text: 'A2uiChatClientOptions', kind: 'comp' },
      { text: ' {' },
    ],
  },
  {
    stage: 'expose',
    spans: [
      { text: '        Generator = generator,' },
    ],
  },
  {
    stage: 'expose',
    spans: [
      { text: '        DefaultFormat = ' },
      { text: 'A2uiInferenceFormat', kind: 'comp' },
      { text: '.Express,' },
    ],
  },
  {
    stage: 'expose',
    spans: [
      { text: '        MaxCompileRetries = ' },
      { text: '1', kind: 'path' },
      { text: ',' },
    ],
  },
  {
    stage: 'expose',
    spans: [
      { text: '        EnableExpressToDirectJsonFallback = ' },
      { text: 'true', kind: 'kw' },
    ],
  },
  {
    stage: 'expose',
    spans: [
      { text: '    }).' },
      { text: 'Build', kind: 'fn' },
      { text: '();' },
    ],
  },
  { stage: 'all', spans: [{ text: '' }] },
  {
    stage: 'expose',
    spans: [
      { text: 'await foreach ', kind: 'kw' },
      { text: '(' },
      { text: 'var ', kind: 'kw' },
      { text: 'u ' },
      { text: 'in ', kind: 'kw' },
      { text: 'client.' },
      { text: 'GetStreamingResponseAsync', kind: 'fn' },
      { text: '(m)) {' },
    ],
  },
  {
    stage: 'bind',
    spans: [
      { text: '    ' },
      { text: 'foreach ', kind: 'kw' },
      { text: '(' },
      { text: 'var ', kind: 'kw' },
      { text: 'op ' },
      { text: 'in ', kind: 'kw' },
      { text: 'u.' },
      { text: 'GetA2uiMessages', kind: 'fn' },
      { text: '()) ' },
      { text: '// 01–03 ops', kind: 'dim' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '        ' },
      { text: 'await ', kind: 'kw' },
      { text: 'ForwardToRendererAsync', kind: 'fn' },
      { text: '(op); ' },
      { text: '// any skin', kind: 'dim' },
    ],
  },
  { stage: 'all', spans: [{ text: '}' }] },
];

export const EXPRESS_LINES: WireLine[] = [
  {
    stage: 'expose',
    spans: [
      { text: 'createSurface', kind: 'fn' },
      { text: '(' },
      { text: '"release-readiness"', kind: 'str' },
      { text: ')' },
    ],
  },
  {
    stage: 'bind',
    spans: [
      { text: '  ' },
      { text: '$/build/package', kind: 'path' },
      { text: ' = ' },
      { text: '"Surfacekraft.A2ui.Extensions.AI"', kind: 'str' },
    ],
  },
  {
    stage: 'bind',
    spans: [
      { text: '  ' },
      { text: '$/build/target', kind: 'path' },
      { text: '  = ' },
      { text: '"net10.0 · Native AOT"', kind: 'str' },
    ],
  },
  {
    stage: 'bind',
    spans: [
      { text: '  ' },
      { text: '$/build/schemas', kind: 'path' },
      { text: ' = ' },
      { text: '"Validated (v0.8 – v1.0)"', kind: 'str' },
    ],
  },
  { stage: 'all', spans: [{ text: '' }] },
  {
    stage: 'hydrate',
    spans: [
      { text: 'root = ' },
      { text: 'Card', kind: 'comp' },
      { text: '(' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '  ' },
      { text: 'Column', kind: 'comp' },
      { text: '([' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '    ' },
      { text: 'Row', kind: 'comp' },
      { text: '([' },
      { text: 'Text', kind: 'comp' },
      { text: '(' },
      { text: '$/build/package', kind: 'path' },
      { text: '),' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '         ' },
      { text: 'Badge', kind: 'comp' },
      { text: '(' },
      { text: '"READY"', kind: 'str' },
      { text: ')]),' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '    ' },
      { text: 'Text', kind: 'comp' },
      { text: '(' },
      { text: '$/build/target', kind: 'path' },
      { text: ', ' },
      { text: 'variant', kind: 'dim' },
      { text: '=' },
      { text: '"caption"', kind: 'str' },
      { text: '),' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '    ' },
      { text: 'Divider', kind: 'comp' },
      { text: '(),' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '    ' },
      { text: 'Text', kind: 'comp' },
      { text: '(' },
      { text: '$/build/schemas', kind: 'path' },
      { text: '),' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '    ' },
      { text: 'Button', kind: 'comp' },
      { text: '(' },
      { text: 'Text', kind: 'comp' },
      { text: '(' },
      { text: '"Approve rollout"', kind: 'str' },
      { text: '),' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '           ' },
      { text: 'action', kind: 'dim' },
      { text: '=' },
      { text: 'Event', kind: 'fn' },
      { text: '(' },
      { text: '"approve_rollout"', kind: 'str' },
      { text: '))' },
    ],
  },
  { stage: 'hydrate', spans: [{ text: '  ])' }] },
  { stage: 'hydrate', spans: [{ text: ')' }] },
];

export const JSON_LINES: WireLine[] = [
  { stage: 'all', spans: [{ text: '[' }] },
  {
    stage: 'expose',
    spans: [
      { text: '  { "version": ' },
      { text: '"1.0"', kind: 'str' },
      { text: ', "' },
      { text: 'createSurface', kind: 'fn' },
      { text: '": { "surfaceId": ' },
      { text: '"release-readiness"', kind: 'str' },
      { text: ' } },' },
    ],
  },
  {
    stage: 'bind',
    spans: [
      { text: '  { "version": ' },
      { text: '"1.0"', kind: 'str' },
      { text: ', "' },
      { text: 'updateDataModel', kind: 'path' },
      { text: '": {' },
    ],
  },
  {
    stage: 'bind',
    spans: [
      { text: '      "surfaceId": ' },
      { text: '"release-readiness"', kind: 'str' },
      { text: ', "path": ' },
      { text: '"/build"', kind: 'path' },
      { text: ',' },
    ],
  },
  {
    stage: 'bind',
    spans: [
      { text: '      "value": {' },
    ],
  },
  {
    stage: 'bind',
    spans: [
      { text: '        "package": ' },
      { text: '"Surfacekraft.A2ui.Extensions.AI"', kind: 'str' },
      { text: ',' },
    ],
  },
  {
    stage: 'bind',
    spans: [
      { text: '        "target":  ' },
      { text: '"net10.0 · Native AOT"', kind: 'str' },
      { text: ',' },
    ],
  },
  {
    stage: 'bind',
    spans: [
      { text: '        "schemas": ' },
      { text: '"Validated (v0.8 – v1.0)"', kind: 'str' },
      { text: ' } } },' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '  { "version": ' },
      { text: '"1.0"', kind: 'str' },
      { text: ', "' },
      { text: 'updateComponents', kind: 'comp' },
      { text: '": {' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '      "surfaceId": ' },
      { text: '"release-readiness"', kind: 'str' },
      { text: ', "components": [' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '        { "id": ' },
      { text: '"root"', kind: 'str' },
      { text: ', "component": ' },
      { text: '"Card"', kind: 'comp' },
      { text: ', "child": ' },
      { text: '"col_1"', kind: 'str' },
      { text: ' },' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '        { "id": ' },
      { text: '"badge_1"', kind: 'str' },
      { text: ', "component": ' },
      { text: '"Badge"', kind: 'comp' },
      { text: ', "text": ' },
      { text: '"READY"', kind: 'str' },
      { text: ' },' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '        { "id": ' },
      { text: '"btn_1"', kind: 'str' },
      { text: ', "component": ' },
      { text: '"Button"', kind: 'comp' },
      { text: ', "event": ' },
      { text: '"approve_rollout"', kind: 'str' },
      { text: ' }' },
    ],
  },
  { stage: 'hydrate', spans: [{ text: '      ] } }' }] },
  { stage: 'all', spans: [{ text: ']' }] },
];

export const FAULT_LINES: WireLine[] = [
  {
    stage: 'all',
    spans: [
      { text: '// Model emits unknown prop in Express stream', kind: 'dim' },
    ],
  },
  {
    stage: 'expose',
    spans: [
      { text: '[Attempt 1 · Express] ', kind: 'dim' },
      { text: 'SchemaError', kind: 'fn' },
      { text: ' at "btn_1":' },
    ],
  },
  {
    stage: 'expose',
    spans: [
      { text: '  unknown prop ' },
      { text: '"onClick"', kind: 'str' },
      { text: ' (expected ' },
      { text: '"action"', kind: 'path' },
      { text: ').' },
    ],
  },
  { stage: 'all', spans: [{ text: '' }] },
  {
    stage: 'bind',
    spans: [
      { text: '[Retry 1 · Corrective] ', kind: 'path' },
      { text: 'MaxCompileRetries = 1' },
    ],
  },
  {
    stage: 'bind',
    spans: [
      { text: '  Appended catalog schema fix prompt to IChatClient.' },
    ],
  },
  { stage: 'all', spans: [{ text: '' }] },
  {
    stage: 'hydrate',
    spans: [
      { text: '[Fallback Guard] ', kind: 'comp' },
      { text: 'DirectJson fallback armed.' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '[Compiled · Validated] ', kind: 'str' },
      { text: 'Emitted 3 valid v1.0 ops' },
    ],
  },
  {
    stage: 'hydrate',
    spans: [
      { text: '  surfaceId=' },
      { text: '"release-readiness"', kind: 'str' },
      { text: ' · 0 broken frames.' },
    ],
  },
];

export interface PackageStation {
  code: string;
  name: string;
  branch: 'core' | 'ai-web' | 'protocols' | 'agents';
  target: string;
  role: string;
  whenToUse: string;
  install: string;
  guideHref: string;
  guideLabel: string;
}

export const PACKAGE_STATIONS: PackageStation[] = [
  {
    code: '01',
    name: 'Surfacekraft.Abstractions',
    branch: 'core',
    target: 'net10.0 · AOT',
    role: 'Shared Cross-Protocol Delta Plugins & Telemetry',
    whenToUse:
      'Register AOT-safe IToolArgsDeltaExtractor adapters for OpenAI, Anthropic, Gemini, or Bedrock (zero vendor packages), share McpAppCollisionPolicy, and emit unified diagnostics.',
    install: 'dotnet add package Surfacekraft.Abstractions --prerelease',
    guideHref: '/docs/supported-protocols/',
    guideLabel: 'Supported Protocols',
  },
  {
    code: '02',
    name: 'Surfacekraft.A2ui.AgentSdk',
    branch: 'core',
    target: 'net10.0 · AOT',
    role: 'Core Protocol, Parser, Validation & Builders',
    whenToUse:
      'Parse or stream Express DSL and DirectJson, validate catalog topologies, build A2uiCatalogSummaryBuilder hints, expand macros, or build surfaces in C#.',
    install: 'dotnet add package Surfacekraft.A2ui.AgentSdk --prerelease',
    guideHref: '/docs/getting-started/',
    guideLabel: 'Getting Started',
  },
  {
    code: '03',
    name: 'Surfacekraft.A2ui.Extensions.AI',
    branch: 'ai-web',
    target: 'net10.0 · AOT',
    role: 'Microsoft.Extensions.AI Delegating Middleware',
    whenToUse:
      'Wrap any IChatClient with .UseA2ui(...) for automatic prompt injection, incremental streaming, corrective validation retries, and DirectJson fallback.',
    install: 'dotnet add package Surfacekraft.A2ui.Extensions.AI --prerelease',
    guideHref: '/docs/extensions-ai/',
    guideLabel: 'Extensions.AI Guide',
  },
  {
    code: '04',
    name: 'Surfacekraft.A2ui.SourceGenerator',
    branch: 'core',
    target: 'netstandard2.0 · Roslyn',
    role: 'Compile-Time C# Catalog Codegen',
    whenToUse:
      'Compile custom catalog.json schemas into zero-reflection, Native AOT-compatible fluent C# component builders and enums at build time.',
    install: 'dotnet add package Surfacekraft.A2ui.SourceGenerator --prerelease',
    guideHref: '/docs/builders-and-source-generator/',
    guideLabel: 'C# Builders & Codegen',
  },
  {
    code: '05',
    name: 'Surfacekraft.A2ui.Hosting.AgUi',
    branch: 'ai-web',
    target: 'net10.0 · ASP.NET Core',
    role: 'Progressive AG-UI SSE Surface Host',
    whenToUse:
      'Stream ACTIVITY_SNAPSHOT and RFC 6902 ACTIVITY_DELTA JSON Patch updates from ASP.NET Core with multi-turn surface reconstruction and run cancellation.',
    install: 'dotnet add package Surfacekraft.A2ui.Hosting.AgUi --prerelease',
    guideHref: '/docs/hosting-agui-and-copilotkit/',
    guideLabel: 'AG-UI & CopilotKit',
  },
  {
    code: '06',
    name: 'Surfacekraft.A2ui.Hosting.CopilotKit',
    branch: 'ai-web',
    target: 'net10.0 · ASP.NET Core',
    role: 'CopilotKit Runtime v2 Endpoints & Envelope',
    whenToUse:
      'Connect ASP.NET Core backends to <CopilotKit> v2 React frontends with A2UI, Intelligent UI, and MCP Apps capability flags on /info.',
    install: 'dotnet add package Surfacekraft.A2ui.Hosting.CopilotKit --prerelease',
    guideHref: '/docs/hosting-agui-and-copilotkit/#copilotkit-integration-surfacekrafta2uihostingcopilotkit',
    guideLabel: 'CopilotKit Setup',
  },
  {
    code: '07',
    name: 'Surfacekraft.IntelligentUi',
    branch: 'protocols',
    target: 'net10.0 · AOT',
    role: 'Open Intelligent UI Core & IChatClient Middleware',
    whenToUse:
      'Stream bespoke sandboxed widgets via .UseIntelligentUi(), validate IUI001–IUI007 with CSP options, register typed host functions, and route across 4 rails.',
    install: 'dotnet add package Surfacekraft.IntelligentUi --prerelease',
    guideHref: '/docs/intelligent-ui/',
    guideLabel: 'Intelligent UI Guide',
  },
  {
    code: '08',
    name: 'Surfacekraft.IntelligentUi.Hosting.AgUi',
    branch: 'protocols',
    target: 'net10.0 · ASP.NET Core',
    role: 'Intelligent UI AG-UI Host & 4-Rail Router',
    whenToUse:
      'Host IntelligentUiWidgetAguiAgent, 4-rail IntelligentUiAguiAgent, MapIntelligentUiSandboxEndpoints, streaming retries, and run observers.',
    install: 'dotnet add package Surfacekraft.IntelligentUi.Hosting.AgUi --prerelease',
    guideHref: '/docs/intelligent-ui/#hybrid-intelligent-ui-routing-intelligentuiaguiagent',
    guideLabel: 'Hybrid Routing',
  },
  {
    code: '09',
    name: 'Surfacekraft.McpApps',
    branch: 'protocols',
    target: 'net10.0 · AOT',
    role: 'MCP Apps (SEP-1865) Core & IChatClient Middleware',
    whenToUse:
      'Use .UseMcpApps() with live tool-input-partial, McpClientAppHostBackend, AddMcpAppClient, McpAppClientSession, caching, CSP validation, and confirmation tokens.',
    install: 'dotnet add package Surfacekraft.McpApps --prerelease',
    guideHref: '/docs/mcp-apps/',
    guideLabel: 'MCP Apps Guide',
  },
  {
    code: '10',
    name: 'Surfacekraft.McpApps.Hosting.AgUi',
    branch: 'protocols',
    target: 'net10.0 · ASP.NET Core',
    role: 'MCP Apps AG-UI Bridge & Mediated Host Endpoints',
    whenToUse:
      'Wrap any AIAgent in McpAppAguiBridgeAgent with collision policies, cross-rail model context, and /resource, /tools/call, /resources/read, and /context endpoints.',
    install: 'dotnet add package Surfacekraft.McpApps.Hosting.AgUi --prerelease',
    guideHref: '/docs/mcp-apps/#hosting--mediating-mcp-apps-over-ag-ui',
    guideLabel: 'Bridge & Mediation',
  },
  {
    code: '11',
    name: 'Surfacekraft.A2ui.AgentSdk.A2a',
    branch: 'agents',
    target: 'net10.0 · AOT',
    role: 'Agent-to-Agent Negotiation & DataParts',
    whenToUse:
      'Negotiate A2UI, Intelligent UI (IntelligentUiA2a), and MCP Apps (McpAppsA2a) capabilities across A2A agent boundaries.',
    install: 'dotnet add package Surfacekraft.A2ui.AgentSdk.A2a --prerelease',
    guideHref: '/docs/agents-a2a-and-rpc/',
    guideLabel: 'Agents, A2A & RPC',
  },
  {
    code: '12',
    name: 'Surfacekraft.A2ui.AgentSdk.AgentFramework',
    branch: 'agents',
    target: 'net10.0 · AOT',
    role: 'Multi-Rail AgentBuilder, Routers & Subagent Maps',
    whenToUse:
      'Compose A2UI, Intelligent UI, and MCP Apps prompts and presentation routers (SurfacekraftAgentBuilder.WithPresentationRouter) and isolate sub-agent IDs.',
    install: 'dotnet add package Surfacekraft.A2ui.AgentSdk.AgentFramework --prerelease',
    guideHref: '/docs/agents-a2a-and-rpc/',
    guideLabel: 'Agent Orchestration',
  },
];

export const PROTOCOL_VERSIONS = [
  {
    version: 'v1.0',
    badge: 'Recommended',
    enumValue: 'A2uiVersion.V10',
    capabilities:
      'createSurface, updateComponents, updateDataModel (explicit null deletion), deleteSurface, @-prefixed envelopes, @path/@call bindings, bidirectional RPC.',
  },
  {
    version: 'v0.9.1',
    badge: 'Supported',
    enumValue: 'A2uiVersion.V091',
    capabilities:
      'application/a2ui+json MIME negotiation and flat component graph operations (createSurface, updateComponents, updateDataModel, deleteSurface).',
  },
  {
    version: 'v0.9',
    badge: 'Supported',
    enumValue: 'A2uiVersion.V09',
    capabilities:
      'Flat component graph architecture, bundled v0.9 Basic Catalog, fluent C# builders, and Roslyn source generator target support.',
  },
  {
    version: 'v0.8',
    badge: 'Legacy Compat',
    enumValue: 'A2uiVersion.V08',
    capabilities:
      'Backward-compatible beginRendering, surfaceUpdate, dataModelUpdate, and deleteSurface wire envelopes.',
  },
];

export function formatInstallSpans(installCommand: string): CodeSpan[] {
  const match = installCommand.match(/^(dotnet)(\s+add\s+package\s+)(\S+)(\s+--\S+)?$/);
  if (!match) {
    return [{ text: installCommand }];
  }
  const spans: CodeSpan[] = [
    { text: match[1], kind: 'fn' },
    { text: match[2] },
    { text: match[3], kind: 'str' },
  ];
  if (match[4]) {
    spans.push({ text: ' ' }, { text: match[4].trim(), kind: 'kw' });
  }
  return spans;
}

export interface QuickstartTab {
  id: string;
  label: string;
  lines: CodeSpan[][];
  code: string;
}

function makeQuickstartTab(id: string, label: string, lines: CodeSpan[][]): QuickstartTab {
  return {
    id,
    label,
    lines,
    code: lines.map((line) => line.map((span) => span.text).join('')).join('\n'),
  };
}

export const QUICKSTART_TABS: QuickstartTab[] = [
  makeQuickstartTab('install', '01 · Install SDK', [
    [{ text: '# Add core A2UI protocol SDK + Microsoft.Extensions.AI middleware', kind: 'dim' }],
    formatInstallSpans('dotnet add package Surfacekraft.A2ui.AgentSdk --prerelease'),
    formatInstallSpans('dotnet add package Surfacekraft.A2ui.Extensions.AI --prerelease'),
    [{ text: '' }],
    [{ text: '# Optional: ASP.NET Core AG-UI progressive SSE host', kind: 'dim' }],
    formatInstallSpans('dotnet add package Surfacekraft.A2ui.Hosting.AgUi --prerelease'),
    [{ text: '' }],
    [{ text: '# Optional: Open Intelligent UI & MCP Apps (SEP-1865)', kind: 'dim' }],
    formatInstallSpans('dotnet add package Surfacekraft.IntelligentUi --prerelease'),
    formatInstallSpans('dotnet add package Surfacekraft.McpApps --prerelease'),
  ]),
  makeQuickstartTab('meai', '02 · Wire UseA2ui', [
    [
      { text: 'var ', kind: 'kw' },
      { text: 'generator = ' },
      { text: 'new ', kind: 'kw' },
      { text: 'A2uiGenerator', kind: 'comp' },
      { text: '([' },
      { text: 'BasicCatalog', kind: 'comp' },
      { text: '.' },
      { text: 'GetConfig', kind: 'fn' },
      { text: '(' },
      { text: 'A2uiVersion', kind: 'comp' },
      { text: '.V10)]);' },
    ],
    [{ text: '' }],
    [
      { text: 'IChatClient ', kind: 'comp' },
      { text: 'client = ' },
      { text: 'new ', kind: 'kw' },
      { text: 'ChatClientBuilder', kind: 'comp' },
      { text: '(innerChatClient)' },
    ],
    [
      { text: '    .' },
      { text: 'UseA2ui', kind: 'fn' },
      { text: '(' },
      { text: 'new ', kind: 'kw' },
      { text: 'A2uiChatClientOptions', kind: 'comp' },
    ],
    [{ text: '    {' }],
    [{ text: '        Generator = generator,' }],
    [
      { text: '        DefaultFormat = ' },
      { text: 'A2uiInferenceFormat', kind: 'comp' },
      { text: '.Express,' },
    ],
    [
      { text: '        MaxCompileRetries = ' },
      { text: '1', kind: 'path' },
      { text: ',' },
    ],
    [
      { text: '        EnableExpressToDirectJsonFallback = ' },
      { text: 'true', kind: 'kw' },
      { text: ',' },
    ],
    [{ text: '    })' }],
    [
      { text: '    .' },
      { text: 'Build', kind: 'fn' },
      { text: '();' },
    ],
  ]),
  makeQuickstartTab('agui', '03 · Host AG-UI SSE', [
    [
      { text: 'builder.Services.' },
      { text: 'AddA2uiAguiHosting', kind: 'fn' },
      { text: '();' },
    ],
    [{ text: '' }],
    [
      { text: 'var ', kind: 'kw' },
      { text: 'app = builder.' },
      { text: 'Build', kind: 'fn' },
      { text: '();' },
    ],
    [
      { text: 'app.' },
      { text: 'UseAguiActivityMessageCompatibility', kind: 'fn' },
      { text: '(' },
      { text: '"/api/agui/agent/default/run"', kind: 'str' },
      { text: ');' },
    ],
    [
      { text: 'app.' },
      { text: 'MapAGUIServer', kind: 'fn' },
      { text: '(' },
    ],
    [
      { text: '    ' },
      { text: '"/api/agui/agent/default/run"', kind: 'str' },
      { text: ',' },
    ],
    [
      { text: '    (' },
      { text: 'HttpContext', kind: 'comp' },
      { text: ' ctx) => ctx.RequestServices.' },
      { text: 'GetRequiredService', kind: 'fn' },
      { text: '<' },
      { text: 'A2uiAguiAgent', kind: 'comp' },
      { text: '>());' },
    ],
  ]),
];
