export interface ProtocolStation {
  id: 'agent' | 'operations' | 'surface';
  code: string;
  label: string;
  sublabel: string;
  summary: string;
}

export const PROTOCOL_STATIONS: ProtocolStation[] = [
  {
    id: 'agent',
    code: 'STN 01',
    label: '.NET Agent',
    sublabel: 'IChatClient · UseA2ui',
    summary:
      'Negotiates supported catalog IDs, injects the compact A2UI Express grammar into system instructions, and streams typed updates.',
  },
  {
    id: 'operations',
    code: 'STN 02',
    label: 'A2UI Operations',
    sublabel: 'Express DSL → v1.0 JSON',
    summary:
      'Compiles each streamed <a2ui> statement into schema-validated createSurface, updateDataModel, and updateComponents messages.',
  },
  {
    id: 'surface',
    code: 'STN 03',
    label: 'Rendered Surface',
    sublabel: '4 Design Systems · 1 Payload',
    summary:
      'Draws the validated component graph in your chosen frontend design system without coupling C# agent code to UI styling.',
  },
];

export const AGENT_CSHARP_SNIPPET = `var generator = new A2uiGenerator([BasicCatalog.GetConfig(A2uiVersion.V10)]);

IChatClient chatClient = new ChatClientBuilder(innerClient)
    .UseA2ui(new A2uiChatClientOptions
    {
        Generator = generator,
        DefaultFormat = A2uiInferenceFormat.Express,
        MaxCompileRetries = 1,
        EnableExpressToDirectJsonFallback = true,
    })
    .Build();

await foreach (var update in chatClient.GetStreamingResponseAsync(messages))
{
    foreach (var op in update.GetA2uiMessages())
        await ForwardToRendererAsync(op); // Progressive v1.0 JSON operations
}`;

export const OPERATIONS_EXPRESS_SNIPPET = `<a2ui>
surface("release-readiness")
$/build/package = "A2ui.Extensions.AI"
$/build/target  = "net10.0 · Native AOT"
$/build/schemas = "Validated (v0.8 – v1.0)"

root = Card(
  Column([
    Row([
      Text($/build/package, variant="h3"),
      Badge("READY")
    ]),
    Text($/build/target, variant="caption"),
    Divider(),
    Text($/build/schemas, variant="body"),
    Button(Text("Approve rollout"), action=Event("approve_rollout"))
  ])
)
</a2ui>`;

export const OPERATIONS_JSON_SNIPPET = `[
  { "version": "1.0", "createSurface": { "surfaceId": "release-readiness", "catalogId": "https://a2ui.org/specification/v1_0/basic_catalog.json" } },
  { "version": "1.0", "updateDataModel": { "surfaceId": "release-readiness", "path": "/build", "value": {
      "package": "A2ui.Extensions.AI",
      "target": "net10.0 · Native AOT",
      "schemas": "Validated (v0.8 – v1.0)"
  } } },
  { "version": "1.0", "updateComponents": { "surfaceId": "release-readiness", "components": [
      { "id": "root", "component": "Card", "child": "col_1" },
      { "id": "btn_1", "component": "Button", "child": "txt_cta", "action": { "event": { "name": "approve_rollout" } } }
  ] } }
]`;

export const FAULT_TRACE_SNIPPET = `[Attempt 1 · Express] SchemaError at component 'btn_1': unknown property 'onClick' (expected 'action').
[Retry 1 · Corrective Prompt] Appended exact catalog schema violation to inner IChatClient.
[Fallback Guard] EnableExpressToDirectJsonFallback = true stands ready if Express retries exhaust.
[Result · Validated] Emitted 3 A2UI v1.0 operations (surfaceId="release-readiness").`;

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
    code: 'PKG 01',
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
    code: 'PKG 02',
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
    code: 'PKG 03',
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
    code: 'PKG 04',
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
    code: 'PKG 05',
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
    code: 'PKG 06',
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
    code: 'PKG 07',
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
    wire: '"1.0"',
    capabilities:
      'createSurface, updateComponents, updateDataModel (explicit null deletion), deleteSurface, @-prefixed envelopes, @path/@call bindings, bidirectional RPC.',
  },
  {
    version: 'v0.9.1',
    badge: 'Supported',
    enumValue: 'A2uiVersion.V091',
    wire: '"v0.9.1"',
    capabilities:
      'application/a2ui+json MIME negotiation and flat component graph operations (createSurface, updateComponents, updateDataModel, deleteSurface).',
  },
  {
    version: 'v0.9',
    badge: 'Supported',
    enumValue: 'A2uiVersion.V09',
    wire: '"v0.9"',
    capabilities:
      'Flat component graph architecture, bundled v0.9 Basic Catalog, fluent C# builders, and Roslyn source generator target support.',
  },
  {
    version: 'v0.8',
    badge: 'Legacy Compat',
    enumValue: 'A2uiVersion.V08',
    wire: '"v0.8"',
    capabilities:
      'Backward-compatible beginRendering, surfaceUpdate, dataModelUpdate, and deleteSurface wire envelopes.',
  },
];

export const QUICKSTART_TABS = [
  {
    id: 'install',
    label: '01 · Install SDK',
    lang: 'powershell',
    code: `# Add core A2UI protocol SDK + Microsoft.Extensions.AI middleware
dotnet add package A2ui.AgentSdk
dotnet add package A2ui.Extensions.AI

# Optional: ASP.NET Core AG-UI progressive SSE host
dotnet add package A2ui.Hosting.AgUi`,
  },
  {
    id: 'meai',
    label: '02 · Wire UseA2ui',
    lang: 'csharp',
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
    lang: 'csharp',
    code: `builder.Services.AddA2uiAguiHosting();

var app = builder.Build();
app.UseAguiActivityMessageCompatibility("/api/agui/agent/default/run");
app.MapAGUIServer(
    "/api/agui/agent/default/run",
    (HttpContext ctx) => ctx.RequestServices.GetRequiredService<A2uiAguiAgent>());`,
  },
];
