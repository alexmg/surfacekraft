export type SequenceStageId = 'expose' | 'data' | 'components' | 'fixed';

export interface DevelopmentStage {
  id: SequenceStageId;
  step: string;
  timer: string;
  verb: string;
  label: string;
  sublabel: string;
  summary: string;
  preferredWire: 'agent' | 'express';
}

export interface WireLine {
  text: string;
  stage: SequenceStageId | 'all';
}

export const DEVELOPMENT_STAGES: DevelopmentStage[] = [
  {
    id: 'expose',
    step: '01',
    timer: '00:01',
    verb: 'EXPOSE',
    label: 'C# Agent',
    sublabel: 'UseA2ui stream',
    summary:
      'Your .NET 10 IChatClient wraps model responses with .UseA2ui(...) and begins streaming an <a2ui> surface.',
    preferredWire: 'agent',
  },
  {
    id: 'data',
    step: '02',
    timer: '00:02',
    verb: 'BATH 1',
    label: 'Data Model',
    sublabel: 'createSurface + data',
    summary:
      'createSurface and updateDataModel arrive first—binding the package title, target runtime, and validation state onto the paper.',
    preferredWire: 'express',
  },
  {
    id: 'components',
    step: '03',
    timer: '00:03',
    verb: 'BATH 2',
    label: 'Components',
    sublabel: 'updateComponents',
    summary:
      'updateComponents streams the Card, Column, Badge, and Button nodes—resolving $/build/* bindings into real UI controls.',
    preferredWire: 'express',
  },
  {
    id: 'fixed',
    step: '04',
    timer: '00:04',
    verb: 'FIXED',
    label: 'Rendered UI',
    sublabel: '4 skins · 1 stream',
    summary:
      'Surface fixed. Switch between A2UI, shadcn/ui, Material 3, or BYOC—zero bytes change in your .NET backend.',
    preferredWire: 'express',
  },
];

export const AGENT_LINES: WireLine[] = [
  { text: 'var generator = new A2uiGenerator(', stage: 'expose' },
  { text: '    [BasicCatalog.GetConfig(A2uiVersion.V10)]);', stage: 'expose' },
  { text: '', stage: 'all' },
  { text: 'IChatClient client = new ChatClientBuilder(inner)', stage: 'expose' },
  { text: '    .UseA2ui(new A2uiChatClientOptions', stage: 'expose' },
  { text: '    {', stage: 'expose' },
  { text: '        Generator = generator,', stage: 'expose' },
  { text: '        DefaultFormat = A2uiInferenceFormat.Express,', stage: 'expose' },
  { text: '        MaxCompileRetries = 1,', stage: 'expose' },
  { text: '        EnableExpressToDirectJsonFallback = true,', stage: 'expose' },
  { text: '    })', stage: 'expose' },
  { text: '    .Build();', stage: 'expose' },
  { text: '', stage: 'all' },
  { text: 'await foreach (var update in client.GetStreamingResponseAsync(msgs))', stage: 'expose' },
  { text: '{', stage: 'expose' },
  { text: '    foreach (var op in update.GetA2uiMessages())', stage: 'data' },
  { text: '        await ForwardToRendererAsync(op); // v1.0 ops', stage: 'components' },
  { text: '}', stage: 'expose' },
];

export const EXPRESS_LINES: WireLine[] = [
  { text: '<a2ui>', stage: 'expose' },
  { text: 'surface("release-readiness")', stage: 'data' },
  { text: '$/build/package = "A2ui.Extensions.AI"', stage: 'data' },
  { text: '$/build/target  = "net10.0 · Native AOT"', stage: 'data' },
  { text: '$/build/schemas = "Validated (v0.8 – v1.0)"', stage: 'data' },
  { text: '', stage: 'all' },
  { text: 'root = Card(', stage: 'components' },
  { text: '  Column([', stage: 'components' },
  { text: '    Row([', stage: 'components' },
  { text: '      Text($/build/package, variant="h3"),', stage: 'components' },
  { text: '      Badge("READY")', stage: 'components' },
  { text: '    ]),', stage: 'components' },
  { text: '    Text($/build/target, variant="caption"),', stage: 'components' },
  { text: '    Divider(),', stage: 'components' },
  { text: '    Text($/build/schemas, variant="body"),', stage: 'components' },
  { text: '    Button(Text("Approve rollout"),', stage: 'components' },
  { text: '           action=Event("approve_rollout"))', stage: 'components' },
  { text: '  ])', stage: 'components' },
  { text: ')', stage: 'components' },
  { text: '</a2ui>', stage: 'fixed' },
];

export const JSON_LINES: WireLine[] = [
  { text: '[', stage: 'all' },
  { text: '  { "version": "1.0", "createSurface": {', stage: 'data' },
  { text: '      "surfaceId": "release-readiness",', stage: 'data' },
  { text: '      "catalogId": ".../v1_0/basic_catalog.json" } },', stage: 'data' },
  { text: '  { "version": "1.0", "updateDataModel": {', stage: 'data' },
  { text: '      "surfaceId": "release-readiness", "path": "/build",', stage: 'data' },
  { text: '      "value": {', stage: 'data' },
  { text: '        "package": "A2ui.Extensions.AI",', stage: 'data' },
  { text: '        "target": "net10.0 · Native AOT",', stage: 'data' },
  { text: '        "schemas": "Validated (v0.8 – v1.0)" } } },', stage: 'data' },
  { text: '  { "version": "1.0", "updateComponents": {', stage: 'components' },
  { text: '      "surfaceId": "release-readiness", "components": [', stage: 'components' },
  { text: '        { "id": "root", "component": "Card", "child": "col_1" },', stage: 'components' },
  { text: '        { "id": "badge_1", "component": "Badge", "text": "READY" },', stage: 'components' },
  { text: '        { "id": "btn_1", "component": "Button",', stage: 'components' },
  { text: '          "action": { "event": { "name": "approve_rollout" } } }', stage: 'components' },
  { text: '      ] } }', stage: 'components' },
  { text: ']', stage: 'all' },
];

export const FAULT_LINES: WireLine[] = [
  { text: '[Attempt 1 · Express] SchemaError at component "btn_1": unknown property "onClick".', stage: 'expose' },
  { text: '[Retry 1 · Corrective] Appended catalog schema fix prompt to inner IChatClient.', stage: 'data' },
  { text: '[Fallback Guard] EnableExpressToDirectJsonFallback = true ready if retries exhaust.', stage: 'components' },
  { text: '[Fixed · Validated] Emitted 3 A2UI v1.0 operations (surfaceId="release-readiness").', stage: 'fixed' },
];

export interface PackageStation {
  code: string;
  name: string;
  branch: 'core' | 'ai-web' | 'agents';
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
    name: 'A2ui.AgentSdk',
    branch: 'core',
    target: 'net10.0 · AOT',
    role: 'Core Protocol, Parser, Validation & Builders',
    whenToUse:
      'Parse or stream Express DSL and DirectJson, validate catalog topologies, expand server-side macros, negotiate capabilities, or build surfaces in C#.',
    install: 'dotnet add package A2ui.AgentSdk',
    guideHref: '/docs/getting-started/',
    guideLabel: 'Getting Started',
  },
  {
    code: '02',
    name: 'A2ui.SourceGenerator',
    branch: 'core',
    target: 'netstandard2.0 · Roslyn',
    role: 'Compile-Time C# Catalog Codegen',
    whenToUse:
      'Compile custom catalog.json schemas into zero-reflection, Native AOT-compatible fluent C# component builders and enums at build time.',
    install: 'dotnet add package A2ui.SourceGenerator',
    guideHref: '/docs/builders-and-source-generator/',
    guideLabel: 'C# Builders & Codegen',
  },
  {
    code: '03',
    name: 'A2ui.Extensions.AI',
    branch: 'ai-web',
    target: 'net10.0 · AOT',
    role: 'Microsoft.Extensions.AI Delegating Middleware',
    whenToUse:
      'Wrap any IChatClient with .UseA2ui(...) for automatic prompt injection, incremental streaming, corrective validation retries, and DirectJson fallback.',
    install: 'dotnet add package A2ui.Extensions.AI',
    guideHref: '/docs/extensions-ai/',
    guideLabel: 'Extensions.AI Guide',
  },
  {
    code: '04',
    name: 'A2ui.Hosting.AgUi',
    branch: 'ai-web',
    target: 'net10.0 · ASP.NET Core',
    role: 'Progressive AG-UI SSE Surface Host',
    whenToUse:
      'Stream ACTIVITY_SNAPSHOT and RFC 6902 ACTIVITY_DELTA JSON Patch updates from ASP.NET Core with multi-turn surface reconstruction and run cancellation.',
    install: 'dotnet add package A2ui.Hosting.AgUi',
    guideHref: '/docs/hosting-agui-and-copilotkit/',
    guideLabel: 'AG-UI & CopilotKit',
  },
  {
    code: '05',
    name: 'A2ui.Hosting.CopilotKit',
    branch: 'ai-web',
    target: 'net10.0 · ASP.NET Core',
    role: 'CopilotKit Runtime v2 Endpoints & Envelope',
    whenToUse:
      'Connect an ASP.NET Core A2UI agent backend directly to <CopilotKit> v2 React frontends and generative-ui-surface envelopes.',
    install: 'dotnet add package A2ui.Hosting.CopilotKit',
    guideHref: '/docs/hosting-agui-and-copilotkit/#copilotkit-integration-a2uihostingcopilotkit',
    guideLabel: 'CopilotKit Setup',
  },
  {
    code: '06',
    name: 'A2ui.AgentSdk.A2a',
    branch: 'agents',
    target: 'net10.0 · AOT',
    role: 'Agent-to-Agent Negotiation & DataParts',
    whenToUse:
      'Negotiate A2UI catalog capabilities across A2A agent boundaries and exchange typed A2uiDataPart payloads.',
    install: 'dotnet add package A2ui.AgentSdk.A2a',
    guideHref: '/docs/agents-a2a-and-rpc/',
    guideLabel: 'Agents, A2A & RPC',
  },
  {
    code: '07',
    name: 'A2ui.AgentSdk.AgentFramework',
    branch: 'agents',
    target: 'net10.0 · AOT',
    role: 'AgentBuilder, Toolsets & Subagent Surface Map',
    whenToUse:
      'Isolate surface IDs across sub-agents (A2uiSubagentMap), expose send_a2ui_json_to_client tools, and orchestrate Microsoft Agent Framework hosts.',
    install: 'dotnet add package A2ui.AgentSdk.AgentFramework',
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

export const QUICKSTART_TABS = [
  {
    id: 'install',
    label: '01 · Install SDK',
    code: `# Add core A2UI protocol SDK + Microsoft.Extensions.AI middleware
dotnet add package A2ui.AgentSdk
dotnet add package A2ui.Extensions.AI

# Optional: ASP.NET Core AG-UI progressive SSE host
dotnet add package A2ui.Hosting.AgUi`,
  },
  {
    id: 'meai',
    label: '02 · Wire UseA2ui',
    code: `var generator = new A2uiGenerator([BasicCatalog.GetConfig(A2uiVersion.V10)]);

IChatClient client = new ChatClientBuilder(innerChatClient)
    .UseA2ui(new A2uiChatClientOptions
    {
        Generator = generator,
        DefaultFormat = A2uiInferenceFormat.Express,
        MaxCompileRetries = 1,
        EnableExpressToDirectJsonFallback = true,
    })
    .Build();`,
  },
  {
    id: 'agui',
    label: '03 · Host AG-UI SSE',
    code: `builder.Services.AddA2uiAguiHosting();

var app = builder.Build();
app.UseAguiActivityMessageCompatibility("/api/agui/agent/default/run");
app.MapAGUIServer(
    "/api/agui/agent/default/run",
    (HttpContext ctx) => ctx.RequestServices.GetRequiredService<A2uiAguiAgent>());`,
  },
];
