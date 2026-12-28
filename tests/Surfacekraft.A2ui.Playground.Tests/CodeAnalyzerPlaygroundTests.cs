using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Utils;
using Surfacekraft.A2ui.Hosting.AgUi;
using Surfacekraft.A2ui.Playground.Agent;
using Surfacekraft.A2ui.Playground.Catalogs;
using Surfacekraft.A2ui.Playground.CodeAnalyzer;
using Surfacekraft.A2ui.Playground.Configuration;
using Surfacekraft.A2ui.Playground.Macros;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace Surfacekraft.A2ui.Playground.Tests;

public sealed class CodeAnalyzerPlaygroundTests
{
    private const string PlaygroundCatalogId = CatalogService.PlaygroundCatalogId;
    private const string CodeAnalyzerCatalogId = CatalogService.CodeAnalyzerCatalogId;

    private sealed class FakeStreamingChatClient : IChatClient
    {
        private readonly Queue<Func<IReadOnlyList<ChatMessage>, ChatOptions?, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>>> _handlers = new();

        public List<IReadOnlyList<ChatMessage>> RecordedCalls { get; } = [];
        public List<ChatOptions?> RecordedOptions { get; } = [];

        public void EnqueueTextReply(string reply, int chunkSize = 32)
        {
            _handlers.Enqueue((_, _, ct) => StreamChunks(reply, chunkSize, ct));
        }

        public void EnqueueHandler(Func<IReadOnlyList<ChatMessage>, ChatOptions?, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>> handler)
        {
            _handlers.Enqueue(handler);
        }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("Sample agent uses streaming.");

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();
            RecordedCalls.Add(list);
            RecordedOptions.Add(options?.Clone());
            if (_handlers.Count == 0)
            {
                throw new InvalidOperationException("No fake LLM reply queued.");
            }

            return _handlers.Dequeue()(list, options, cancellationToken);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }

        private static async IAsyncEnumerable<ChatResponseUpdate> StreamChunks(
            string reply,
            int chunkSize,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            for (var i = 0; i < reply.Length; i += chunkSize)
            {
                ct.ThrowIfCancellationRequested();
                yield return new ChatResponseUpdate(ChatRole.Assistant, reply.Substring(i, Math.Min(chunkSize, reply.Length - i)));
                await Task.Yield();
            }
        }
    }

    private sealed class FakeCodeAnalyzerMcpService : ICodeAnalyzerMcpService
    {
        private CodeAnalyzerWorkspaceInfo? _activeWorkspace;

        public FakeCodeAnalyzerMcpService(string? initialWorkspacePath = null)
        {
            var defPath = initialWorkspacePath ?? Path.GetFullPath("repo/Surfacekraft.slnx");
            _activeWorkspace = new CodeAnalyzerWorkspaceInfo(
                Name: "A2ui",
                Path: defPath,
                SolutionRoot: Path.GetDirectoryName(defPath),
                ProjectCount: 14,
                Projects: ["Surfacekraft.A2ui.AgentSdk", "Surfacekraft.A2ui.Extensions.AI", "Surfacekraft.A2ui.Hosting.AgUi", "Surfacekraft.A2ui.Playground"],
                SdkStyleCount: 14,
                LegacyCount: 0);
            ActiveWorkspacePath = defPath;
            DefaultSolutionPath = defPath;
        }

        public CodeAnalyzerConnectionStatus Status { get; set; } = CodeAnalyzerConnectionStatus.Ready;
        public string? StatusMessage { get; set; } = "Connected to Glider Roslyn MCP";
        public string? ActiveWorkspacePath { get; set; }
        public string? DefaultSolutionPath { get; set; }
        public bool FileWatcherEnabled { get; set; } = true;
        public string? FileWatcherState { get; set; } = "Active";
        public IReadOnlyList<AIFunction> AnalysisTools { get; set; } = [];

        public List<(string Path, bool IncludeProjects)> LoadCalls { get; } = [];
        public int ReloadCalls { get; private set; }
        public int UnloadCalls { get; private set; }
        public bool FailNextOperation { get; set; }
        public string? FailOperationMessage { get; set; }

        public Task EnsureConnectedAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<CodeAnalyzerWorkspaceState> GetWorkspaceStateAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(BuildState());

        public Task<CodeAnalyzerOperationResult> LoadWorkspaceAsync(
            string path,
            bool includeProjects = true,
            CancellationToken cancellationToken = default)
        {
            LoadCalls.Add((path, includeProjects));
            if (FailNextOperation)
            {
                FailNextOperation = false;
                return Task.FromResult(new CodeAnalyzerOperationResult(
                    Success: false,
                    Error: FailOperationMessage ?? "Simulated load failure.",
                    State: BuildState()));
            }

            var fullPath = Path.GetFullPath(path);
            var scan = ScanSolutionManifest(fullPath);
            _activeWorkspace = new CodeAnalyzerWorkspaceInfo(
                Name: Path.GetFileNameWithoutExtension(fullPath),
                Path: fullPath,
                SolutionRoot: Path.GetDirectoryName(fullPath),
                ProjectCount: scan.ProjectCount > 0 ? scan.ProjectCount : 2,
                Projects: scan.ProjectNames,
                SdkStyleCount: scan.ProjectCount > 0 ? scan.ProjectCount : 2,
                LegacyCount: 0);
            ActiveWorkspacePath = fullPath;

            return Task.FromResult(new CodeAnalyzerOperationResult(
                Success: true,
                Error: null,
                State: BuildState()));
        }

        public Task<CodeAnalyzerOperationResult> ReloadWorkspaceAsync(
            bool includeProjects = true,
            CancellationToken cancellationToken = default)
        {
            ReloadCalls++;
            if (FailNextOperation || _activeWorkspace is null)
            {
                FailNextOperation = false;
                return Task.FromResult(new CodeAnalyzerOperationResult(
                    Success: false,
                    Error: FailOperationMessage ?? "No workspace is currently loaded.",
                    State: BuildState()));
            }

            return Task.FromResult(new CodeAnalyzerOperationResult(
                Success: true,
                Error: null,
                State: BuildState()));
        }

        public Task<CodeAnalyzerOperationResult> UnloadWorkspaceAsync(
            CancellationToken cancellationToken = default)
        {
            UnloadCalls++;
            if (_activeWorkspace is null)
            {
                return Task.FromResult(new CodeAnalyzerOperationResult(
                    Success: false,
                    Error: "No workspace is currently loaded.",
                    State: BuildState()));
            }

            _activeWorkspace = null;
            ActiveWorkspacePath = null;
            return Task.FromResult(new CodeAnalyzerOperationResult(
                Success: true,
                Error: null,
                State: BuildState()));
        }

        public SolutionManifestScan ScanSolutionManifest(string path)
        {
            if (!File.Exists(path) || !path.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase))
            {
                return new SolutionManifestScan(0, []);
            }

            var doc = System.Xml.Linq.XDocument.Load(path);
            var names = doc.Descendants("Project")
                .Select(e => e.Attribute("Path")?.Value)
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => Path.GetFileNameWithoutExtension(p!.Replace('\\', '/')))
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToList();
            return new SolutionManifestScan(names.Count, names);
        }

        private CodeAnalyzerWorkspaceState BuildState() =>
            new(
                Status: Status,
                StatusMessage: StatusMessage,
                DefaultSolutionPath: DefaultSolutionPath,
                ActiveWorkspace: _activeWorkspace,
                FileWatcherEnabled: FileWatcherEnabled,
                FileWatcherState: _activeWorkspace is null ? "Stopped" : FileWatcherState,
                ProviderName: GliderMcpService.ProviderDisplayName);
    }

    private sealed class CodeAnalyzerFactory(
        FakeStreamingChatClient chatClient,
        FakeCodeAnalyzerMcpService analyzerService)
        : WebApplicationFactory<A2uiPlaygroundAgent>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("OPENAI_ENDPOINT", "https://example.invalid/v1");
            builder.UseSetting("OPENAI_MODEL", "gpt-analyzer-test");
            builder.UseSetting("OPENAI_API_KEY", "test-key");
            builder.UseSetting("PLAYGROUND_FRONTEND_URL", "http://127.0.0.1:3199");
            builder.UseSetting("CODE_ANALYZER_ENABLED", "false");
            builder.UseSetting("MCP_APPS_DEMO_ENABLED", "false");
            builder.UseSetting("PLAYGROUND_MCP_CONFIG_PATH", Path.Combine(Path.GetTempPath(), $"a2ui-ca-test-{Guid.NewGuid():N}", "mcp.json"));
            builder.UseSetting("PLAYGROUND_PROVIDERS_CONFIG_PATH", Path.Combine(Path.GetTempPath(), $"a2ui-ca-test-{Guid.NewGuid():N}", "providers.json"));

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IChatClient>();
                services.AddSingleton<IChatClient>(sp => chatClient
                    .AsBuilder()
                    .UseFunctionInvocation(configure: fi => fi.MaximumIterationsPerRequest = 12)
                    .Build(sp));

                services.RemoveAll<ICodeAnalyzerMcpService>();
                services.AddSingleton<ICodeAnalyzerMcpService>(analyzerService);
            });
        }
    }

    private static async Task<List<JsonObject>> ParseSseEventsAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("text/event-stream");

        var raw = await response.Content.ReadAsStringAsync();
        var events = new List<JsonObject>();
        foreach (var line in raw.Split('\n'))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("data:", StringComparison.Ordinal))
            {
                continue;
            }

            var json = trimmed["data:".Length..].Trim();
            if (json.Length == 0 || json == "[DONE]")
            {
                continue;
            }

            if (JsonNode.Parse(json) is JsonObject obj)
            {
                events.Add(obj);
            }
        }

        return events;
    }

    [Fact]
    public async Task CatalogEndpoint_And_CatalogService_ExposeAndResolveCodeAnalyzerCatalog()
    {
        var fakeLlm = new FakeStreamingChatClient();
        var fakeAnalyzer = new FakeCodeAnalyzerMcpService();
        using var factory = new CodeAnalyzerFactory(fakeLlm, fakeAnalyzer);
        using var client = factory.CreateClient();

        var resp = await client.GetAsync("/api/catalog");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = JsonNode.Parse(await resp.Content.ReadAsStringAsync())!.AsObject();

        var catalogs = body["catalogs"]!.AsArray().OfType<JsonObject>().ToList();
        catalogs.Select(c => c["id"]!.GetValue<string>()).Should().Contain([
            "playground-inference",
            "playground-transport",
            "code-analyzer-inference",
            "code-analyzer-transport",
            "basic-v10",
        ]);

        var caInference = catalogs.Single(c => c["id"]!.GetValue<string>() == "code-analyzer-inference");
        caInference["catalogId"]!.GetValue<string>().Should().Be(CodeAnalyzerCatalogId);
        caInference["macroCount"]!.GetValue<int>().Should().Be(7);
        caInference["componentCount"]!.GetValue<int>().Should().Be(124);
        caInference["prompts"]?["express"]?["chars"]?.GetValue<int>().Should().BeGreaterThan(100);
        caInference["prompts"]?["express"]?["snippet"]?.GetValue<string>().Should().Contain("ProjectHealthCard");
        caInference["prompts"]?["express"]?["snippet"]?.GetValue<string>().Should().Contain("PackageDriftCard");
        caInference["prompts"]?["express"]?["snippet"]?.GetValue<string>().Should().Contain("SemanticQueryBuilder");
        caInference["prompts"]?["express"]?["snippet"]?.GetValue<string>().Should().Contain("DiffPreviewCard");
        caInference["prompts"]?["json"]?["snippet"]?.GetValue<string>().Should().Contain("SymbolCard");

        var caComponents = caInference["components"]!.AsArray()
            .OfType<JsonObject>()
            .Select(c => c["name"]!.GetValue<string>())
            .ToHashSet(StringComparer.Ordinal);
        caComponents.Should().Contain(["GraphView", "SymbolCard", "DependencyGraph", "DiagnosticList", "HierarchyTree", "ApiDiffList"]);
        caComponents.Should().Contain([
            "OperationProgress",
            "McpErrorNotice",
            "ProjectHealthCard",
            "ComplexityHotspot",
            "PackageDriftCard",
            "SemanticQueryBuilder",
            "DiffPreviewCard",
        ]);
        caComponents.Should().NotContain(["FlightCard", "ProductCard", "WeatherReport", "RouteMap"]);

        var caTransport = catalogs.Single(c => c["id"]!.GetValue<string>() == "code-analyzer-transport");
        caTransport["componentCount"]!.GetValue<int>().Should().Be(117);
        caTransport["macroCount"]!.GetValue<int>().Should().Be(0);
        caTransport["prunedComponents"]!.AsArray().Select(n => n!.GetValue<string>())
            .Should().Contain([
                "OperationProgress",
                "McpErrorNotice",
                "ProjectHealthCard",
                "ComplexityHotspot",
                "PackageDriftCard",
                "SemanticQueryBuilder",
                "DiffPreviewCard",
            ]);

        var catalogService = factory.Services.GetRequiredService<CatalogService>();
        catalogService.ResolveProfile(CodeAnalyzerCatalogId).CatalogId.Should().Be(CodeAnalyzerCatalogId);
        catalogService.ResolveProfile("code-analyzer").CatalogId.Should().Be(CodeAnalyzerCatalogId);
        catalogService.ResolveProfile("glider").CatalogId.Should().Be(CodeAnalyzerCatalogId);
        catalogService.ResolveProfile("playground").CatalogId.Should().Be(PlaygroundCatalogId);
        catalogService.ResolveProfile(null).CatalogId.Should().Be(PlaygroundCatalogId);
    }

    [Fact]
    public void CodeAnalyzerMacros_ExpandOperationProgressWithReactiveBindingsAndAllAnalysisMacros()
    {
        var fakeLlm = new FakeStreamingChatClient();
        var fakeAnalyzer = new FakeCodeAnalyzerMcpService();
        using var factory = new CodeAnalyzerFactory(fakeLlm, fakeAnalyzer);
        var catalogService = factory.Services.GetRequiredService<CatalogService>();

        var (components, dataModel) = catalogService.BuildOperationProgressSurface(
            surfaceId: "prog-1",
            title: "Loading Test.slnx",
            subtitle: "C:/repo/Test.slnx",
            status: "Loading",
            percent: 42,
            phase: "Compiling projects",
            elapsed: "1.2s",
            details: [("Target", "Test.slnx", null), ("Projects", 14, null)],
            steps: [("Scan manifest", "done", "0ms", "14 projects"), ("Load workspace", "current", "1.2s", null)]);

        components.Any(c => c["component"]?.GetValue<string>() == "OperationProgress").Should().BeFalse();
        components.Any(c => c["id"]?.GetValue<string>() == "root" && c["component"]?.GetValue<string>() == "Card").Should().BeTrue();
        components.Any(c =>
            c["component"]?.GetValue<string>() == "Progress" &&
            c["value"]?["@path"]?.GetValue<string>() == "/progress/percent" &&
            c["indeterminate"]?["@path"]?.GetValue<string>() == "/progress/indeterminate").Should().BeTrue();
        components.Any(c =>
            c["component"]?.GetValue<string>() == "Timeline" &&
            c["items"]?["@path"]?.GetValue<string>() == "/progress/steps").Should().BeTrue();
        dataModel["progress"]?["percent"]?.GetValue<double>().Should().Be(42);
        dataModel["progress"]?["indeterminate"]?.GetValue<bool>().Should().BeFalse();
        dataModel["progress"]?["status"]?.GetValue<string>().Should().Be("Loading");

        var (indetComponents, indetDataModel) = catalogService.BuildOperationProgressSurface(
            surfaceId: "prog-indet",
            title: "Analyzing .NET workspace",
            subtitle: "Code Analyzer MCP",
            status: "Analyzing",
            percent: null,
            phase: "Running analyze_complexity",
            elapsed: "0.4s",
            indeterminate: true);

        indetComponents.Any(c =>
            c["component"]?.GetValue<string>() == "Progress" &&
            c["indeterminate"]?["@path"]?.GetValue<string>() == "/progress/indeterminate").Should().BeTrue();
        indetDataModel["progress"]?["indeterminate"]?.GetValue<bool>().Should().BeTrue();
        indetDataModel["progress"]?.AsObject().ContainsKey("percent").Should().BeFalse();

        var directIndetMacro = new JsonObject
        {
            ["version"] = A2uiSurfaceEmitter.A2uiVersion,
            ["createSurface"] = new JsonObject
            {
                ["surfaceId"] = "macro-indet-direct",
                ["catalogId"] = CodeAnalyzerCatalogId,
                ["components"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["id"] = "root",
                        ["component"] = "OperationProgress",
                        ["title"] = "Analyzing .NET workspace",
                        ["status"] = "Analyzing",
                        ["indeterminate"] = true,
                        ["phase"] = "Running analyze_complexity",
                    },
                },
            },
        };
        var expandedIndetDirect = catalogService.CodeAnalyzer.MacroExpander.TransformToTransport([directIndetMacro]);
        RendererState.ValidatePayload(expandedIndetDirect, [catalogService.CodeAnalyzer.TransportCatalog]);
        var (directIndetComps, _) = A2uiSurfaceStateExtractor.ExtractSurfaceState(expandedIndetDirect);
        var directProgress = directIndetComps.Single(c => c["component"]?.GetValue<string>() == "Progress");
        directProgress["indeterminate"]?.GetValue<bool>().Should().BeTrue();
        directProgress.ContainsKey("value").Should().BeFalse();

        var createMacros = new JsonObject
        {
            ["version"] = A2uiSurfaceEmitter.A2uiVersion,
            ["createSurface"] = new JsonObject
            {
                ["surfaceId"] = "macros-test",
                ["catalogId"] = CodeAnalyzerCatalogId,
                ["components"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["id"] = "root",
                        ["component"] = "Column",
                        ["children"] = new JsonArray("ph1", "ch1", "pkg1", "sq1", "diff1", "diffClean", "err1"),
                    },
                    new JsonObject
                    {
                        ["id"] = "ph1",
                        ["component"] = "ProjectHealthCard",
                        ["project"] = "Surfacekraft.A2ui.AgentSdk",
                        ["status"] = "Warning",
                        ["complexityHotspots"] = 3,
                        ["maxComplexity"] = 18,
                        ["unusedSymbols"] = 2,
                        ["unusedParameters"] = 1,
                        ["warningsCount"] = 4,
                        ["errorsCount"] = 0,
                        ["linesOfCode"] = 4820,
                        ["packageDrift"] = 1,
                        ["topHotspot"] = "MacroExpander.Expand (CC 18)",
                    },
                    new JsonObject
                    {
                        ["id"] = "ch1",
                        ["component"] = "ComplexityHotspot",
                        ["symbol"] = "MacroExpander.Expand",
                        ["signature"] = "public A2uiSurface Expand(A2uiSurface surface)",
                        ["project"] = "Surfacekraft.A2ui.AgentSdk",
                        ["file"] = "MacroExpander.cs",
                        ["line"] = 92,
                        ["cyclomatic"] = 18,
                        ["linesOfCode"] = 115,
                        ["methodCount"] = 1,
                        ["severity"] = "high",
                        ["recommendation"] = "Extract nested loop handling.",
                    },
                    new JsonObject
                    {
                        ["id"] = "pkg1",
                        ["component"] = "PackageDriftCard",
                        ["packageId"] = "Microsoft.Extensions.AI",
                        ["versions"] = new JsonArray("9.5.0", "9.6.0"),
                        ["projectCount"] = 4,
                        ["recommendedVersion"] = "9.6.0",
                        ["hasAuditFinding"] = true,
                        ["auditSummary"] = "Align minor versions across test projects.",
                        ["severity"] = "moderate",
                        ["onAction"] = new JsonObject
                        {
                            ["event"] = new JsonObject { ["name"] = "inspect_package" },
                        },
                    },
                    new JsonObject
                    {
                        ["id"] = "sq1",
                        ["component"] = "SemanticQueryBuilder",
                        ["title"] = "Search workspace symbols",
                        ["projects"] = new JsonArray("Surfacekraft.A2ui.AgentSdk", "Surfacekraft.A2ui.Extensions.AI"),
                        ["basePath"] = "/query",
                        ["actionName"] = "run_semantic_query",
                    },
                    new JsonObject
                    {
                        ["id"] = "diff1",
                        ["component"] = "DiffPreviewCard",
                        ["filePath"] = "samples/Surfacekraft.A2ui.Playground/CatalogService.cs",
                        ["operation"] = "organize_usings",
                        ["project"] = "Surfacekraft.A2ui.Playground",
                        ["hasChanges"] = true,
                        ["hunkCount"] = 1,
                        ["summary"] = "Removed 2 unused directives.",
                        ["diff"] = "--- a/CatalogService.cs\n+++ b/CatalogService.cs\n@@ -1,2 +1,1 @@\n-using System.Diagnostics;\n using Surfacekraft.A2ui.AgentSdk;",
                    },
                    new JsonObject
                    {
                        ["id"] = "diffClean",
                        ["component"] = "DiffPreviewCard",
                        ["filePath"] = "src/Surfacekraft.A2ui.AgentSdk/Clean.cs",
                        ["operation"] = "format_document",
                        ["hasChanges"] = false,
                        ["diff"] = "",
                    },
                    new JsonObject
                    {
                        ["id"] = "err1",
                        ["component"] = "McpErrorNotice",
                        ["code"] = "NoSolutionLoaded",
                        ["title"] = "Workspace not loaded",
                        ["message"] = "Load a solution or project before analyzing symbols.",
                        ["actionLabel"] = "Reload workspace",
                        ["onAction"] = new JsonObject
                        {
                            ["event"] = new JsonObject { ["name"] = "reload_workspace" },
                        },
                    },
                },
            },
        };

        var expanded = catalogService.CodeAnalyzer.MacroExpander.TransformToTransport([createMacros]);
        RendererState.ValidatePayload(expanded, [catalogService.CodeAnalyzer.TransportCatalog]);

        var (expandedComps, _) = A2uiSurfaceStateExtractor.ExtractSurfaceState(expanded);
        var unexpanded = expandedComps
            .Where(c => CodeAnalyzerMacros.ExpandedMacroNames.Contains(c["component"]?.GetValue<string>() ?? ""))
            .Select(c => $"{c["id"]?.GetValue<string>()}:{c["component"]?.GetValue<string>()}")
            .ToList();
        unexpanded.Should().BeEmpty();

        foreach (var macroId in new[] { "ph1", "ch1", "pkg1", "sq1", "diff1", "diffClean", "err1" })
        {
            expandedComps.Any(c => c["id"]?.GetValue<string>() == macroId && c["component"]?.GetValue<string>() == "Card")
                .Should().BeTrue($"macro '{macroId}' should expand with a Card root");
        }

        // SemanticQueryBuilder expands to bound Select/TextField/CheckBox controls using "all" default options and submit action.
        var sqSelect = expandedComps.First(c =>
            c["id"]!.GetValue<string>().StartsWith("sq1__", StringComparison.Ordinal) &&
            c["component"]?.GetValue<string>() == "Select" &&
            c["value"]?["@path"]?.GetValue<string>() == "/query/project");
        sqSelect["options"]![0]!["value"]!.GetValue<string>().Should().Be("all");
        expandedComps.Any(c =>
            c["id"]!.GetValue<string>().StartsWith("sq1__", StringComparison.Ordinal) &&
            c["component"]?.GetValue<string>() == "Button" &&
            c["onClick"]?["event"]?["name"]?.GetValue<string>() == "run_semantic_query").Should().BeTrue();

        // DiffPreviewCard expands to unified diff CodeBlock + dry-run Badge, and clean Alert when hasChanges=false.
        expandedComps.Any(c =>
            c["id"]!.GetValue<string>().StartsWith("diff1__", StringComparison.Ordinal) &&
            c["component"]?.GetValue<string>() == "CodeBlock" &&
            c["language"]?.GetValue<string>() == "diff").Should().BeTrue();
        expandedComps.Any(c =>
            c["id"]!.GetValue<string>().StartsWith("diffClean__", StringComparison.Ordinal) &&
            c["component"]?.GetValue<string>() == "Alert" &&
            c["title"]?.GetValue<string>() == "Already clean").Should().BeTrue();

        // McpErrorNotice includes Alert child.
        expandedComps.Any(c =>
            c["id"]!.GetValue<string>().StartsWith("err1__", StringComparison.Ordinal) &&
            c["component"]?.GetValue<string>() == "Alert").Should().BeTrue();
    }

    [Fact]
    public void SemanticQueryBuilderAndDiffPreviewCard_CompileAndValidateAcrossExpressAndDirectJson()
    {
        var fakeLlm = new FakeStreamingChatClient();
        var fakeAnalyzer = new FakeCodeAnalyzerMcpService();
        using var factory = new CodeAnalyzerFactory(fakeLlm, fakeAnalyzer);
        var catalogService = factory.Services.GetRequiredService<CatalogService>();
        var profile = catalogService.CodeAnalyzer;

        string[] all14Projects =
        [
            "Surfacekraft.A2ui.AgentSdk",
            "Surfacekraft.A2ui.AgentSdk.Tests",
            "Surfacekraft.A2ui.AppHost",
            "Surfacekraft.A2ui.Extensions.AI",
            "Surfacekraft.A2ui.Extensions.AI.Tests",
            "Surfacekraft.A2ui.Hosting.AgUi",
            "Surfacekraft.A2ui.Hosting.AgUi.Tests",
            "Surfacekraft.A2ui.Hosting.CopilotKit",
            "Surfacekraft.A2ui.Hosting.CopilotKit.Tests",
            "Surfacekraft.A2ui.Playground",
            "Surfacekraft.A2ui.Playground.Tests",
            "Surfacekraft.A2ui.ServiceDefaults",
            "Surfacekraft.A2ui.Web",
            "Surfacekraft.A2ui.Web.Tests",
        ];

        // 1. Express compilation using positional required args on DiffPreviewCard (skipping optional project)
        //    and single-line escaped diff containing C# triple-quote literals.
        var expressBlock = """
            <a2ui>
            root = Column([heading, builder, diff_card], gap=4)
            heading = Heading("Semantic Query Builder & Dry-Run Diff Preview", level="2")
            builder = SemanticQueryBuilder(
              "Search solution symbols",
              "Choose a project, kind, or pattern to query with semantic_query.",
              [
                "Surfacekraft.A2ui.AgentSdk",
                "Surfacekraft.A2ui.AgentSdk.Tests",
                "Surfacekraft.A2ui.AppHost",
                "Surfacekraft.A2ui.Extensions.AI",
                "Surfacekraft.A2ui.Extensions.AI.Tests",
                "Surfacekraft.A2ui.Hosting.AgUi",
                "Surfacekraft.A2ui.Hosting.AgUi.Tests",
                "Surfacekraft.A2ui.Hosting.CopilotKit",
                "Surfacekraft.A2ui.Hosting.CopilotKit.Tests",
                "Surfacekraft.A2ui.Playground",
                "Surfacekraft.A2ui.Playground.Tests",
                "Surfacekraft.A2ui.ServiceDefaults",
                "Surfacekraft.A2ui.Web",
                "Surfacekraft.A2ui.Web.Tests"
              ]
            )
            diff_card = DiffPreviewCard(
              "samples/Surfacekraft.A2ui.Playground/A2uiPlaygroundAgent.cs",
              "format_document",
              "--- a/A2uiPlaygroundAgent.cs\n+++ b/A2uiPlaygroundAgent.cs\n@@ -1,3 +1,3 @@\n-var prompt = \"\"\"hello\"\"\";\n+var prompt = \"\"\"hello\"\"\";\n"
            )
            </a2ui>
            """;

        var expressProcessor = new A2uiRequestProcessor(
            [profile.Catalog],
            formatFactory: new ExpressFormatFactory(surfaceId: "ca-express-1"));
        var expressMessages = expressProcessor.ParseResponse(expressBlock)
            .OfType<A2uiPart>()
            .SelectMany(p => p.A2ui)
            .ToList();
        var expressExpanded = profile.MacroExpander.TransformToTransport(expressMessages);
        RendererState.ValidatePayload(expressExpanded, [profile.TransportCatalog]);

        var (expressComps, _) = A2uiSurfaceStateExtractor.ExtractSurfaceState(expressExpanded);
        expressComps.Any(c => c["component"]?.GetValue<string>() == "CodeBlock" && c["language"]?.GetValue<string>() == "diff")
            .Should().BeTrue();
        var expressProjectSelect = expressComps.First(c =>
            c["component"]?.GetValue<string>() == "Select" &&
            c["value"]?["@path"]?.GetValue<string>() == "/query/project");
        expressProjectSelect["options"]!.AsArray().Count.Should().Be(1 + all14Projects.Length);

        // 2. DirectJson progressive streaming with 14 projects + realistic unified diff (Windows paths, \u002B, \r\n).
        var directJsonObj = new JsonArray
        {
            new JsonObject
            {
                ["version"] = "1.0",
                ["createSurface"] = new JsonObject
                {
                    ["surfaceId"] = "ca-json-1",
                    ["catalogId"] = CodeAnalyzerCatalogId,
                },
            },
            new JsonObject
            {
                ["version"] = "1.0",
                ["updateComponents"] = new JsonObject
                {
                    ["surfaceId"] = "ca-json-1",
                    ["components"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["id"] = "root",
                            ["component"] = "Column",
                            ["children"] = new JsonArray("heading", "builder", "diff_card"),
                            ["gap"] = 4,
                        },
                        new JsonObject
                        {
                            ["id"] = "heading",
                            ["component"] = "Heading",
                            ["text"] = "Semantic Query Builder & Dry-Run Diff Preview",
                            ["level"] = "2",
                        },
                        new JsonObject
                        {
                            ["id"] = "builder",
                            ["component"] = "SemanticQueryBuilder",
                            ["title"] = "Search solution symbols",
                            ["projects"] = new JsonArray(all14Projects.Select(p => JsonValue.Create(p)!).ToArray()),
                        },
                        new JsonObject
                        {
                            ["id"] = "diff_card",
                            ["component"] = "DiffPreviewCard",
                            ["filePath"] = "D:\\alexmg\\surfacekraft\\samples\\Surfacekraft.A2ui.Playground\\CatalogService.cs",
                            ["operation"] = "organize_usings",
                            ["diff"] = "--- a/CatalogService.cs\r\n+++ b/CatalogService.cs\r\n@@ -1,3 +1,2 @@\r\n-using System.Unused;\r\n+using System.Text;",
                            ["project"] = "Surfacekraft.A2ui.Playground",
                            ["hasChanges"] = true,
                            ["hunkCount"] = 1,
                        },
                    },
                },
            },
        };

        var directJsonReply = $"<a2ui-json>\n{directJsonObj.ToJsonString()}\n</a2ui-json>";
        var jsonProcessor = new A2uiRequestProcessor(
            [profile.Catalog],
            formatFactory: new DirectJsonFormatFactory());
        var stream = jsonProcessor.OpenStream(wrapped: true);
        var streamedOps = new List<JsonObject>();
        for (var i = 0; i < directJsonReply.Length; i += 17)
        {
            var chunk = directJsonReply.Substring(i, Math.Min(17, directJsonReply.Length - i));
            foreach (var part in stream.Feed(chunk))
            {
                if (part is A2uiPart a2ui)
                {
                    streamedOps.AddRange(a2ui.A2ui);
                }
            }
        }
        foreach (var part in stream.Close())
        {
            if (part is A2uiPart a2ui)
            {
                streamedOps.AddRange(a2ui.A2ui);
            }
        }

        var directMessages = jsonProcessor.ParseResponse(directJsonReply)
            .OfType<A2uiPart>()
            .SelectMany(p => p.A2ui)
            .ToList();
        var directExpanded = profile.MacroExpander.TransformToTransport(directMessages);
        RendererState.ValidatePayload(directExpanded, [profile.TransportCatalog]);
        streamedOps.Should().NotBeEmpty();
    }

    [Fact]
    public async Task CSharpAndExpressEndpoints_ResolveCodeAnalyzerCatalogAndFormatCodeAnalyzerComponents()
    {
        var fakeLlm = new FakeStreamingChatClient();
        var fakeAnalyzer = new FakeCodeAnalyzerMcpService();
        using var factory = new CodeAnalyzerFactory(fakeLlm, fakeAnalyzer);
        using var client = factory.CreateClient();

        var payload = new JsonObject
        {
            ["ops"] = new JsonArray
            {
                new JsonObject
                {
                    ["version"] = "1.0",
                    ["createSurface"] = new JsonObject
                    {
                        ["surfaceId"] = "ca-inspect-1",
                        ["catalogId"] = CodeAnalyzerCatalogId,
                        ["components"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["id"] = "sym-1",
                                ["component"] = "SymbolCard",
                                ["name"] = "A2uiChatClient",
                                ["kind"] = "class",
                                ["project"] = "Surfacekraft.A2ui.Extensions.AI",
                            },
                            new JsonObject
                            {
                                ["id"] = "diag-1",
                                ["component"] = "DiagnosticList",
                                ["items"] = new JsonArray
                                {
                                    new JsonObject
                                    {
                                        ["id"] = "CA1822",
                                        ["severity"] = "info",
                                        ["message"] = "Mark members as static",
                                    },
                                },
                            },
                            new JsonObject
                            {
                                ["id"] = "root",
                                ["component"] = "Column",
                                ["children"] = new JsonArray("sym-1", "diag-1"),
                            },
                        },
                    },
                },
            },
        };

        var csharpResp = await client.PostAsync(
            "/api/csharp?catalogId=code-analyzer",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));
        csharpResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var csharpJson = JsonNode.Parse(await csharpResp.Content.ReadAsStringAsync())!.AsObject();
        var code = csharpJson["code"]!.GetValue<string>();
        code.Should().Contain("CodeAnalyzerCatalog.SymbolCard(");
        code.Should().Contain("CodeAnalyzerCatalog.DiagnosticList(");
        code.Should().Contain("CodeAnalyzerCatalog.BuildSurfaceMessages(\"ca-inspect-1\", root)");

        var expressResp = await client.PostAsync(
            $"/api/express?catalogId={Uri.EscapeDataString(CodeAnalyzerCatalogId)}",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));
        expressResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var expressJson = JsonNode.Parse(await expressResp.Content.ReadAsStringAsync())!.AsObject();
        expressJson["renamed"]!.GetValue<int>().Should().Be(2);
        var express = expressJson["express"]!.GetValue<string>();
        express.Should().Contain("sym_1 = SymbolCard(");
        express.Should().Contain("diag_1 = DiagnosticList(");
        express.Should().Contain("root = Column([sym_1, diag_1])");
    }

    [Fact]
    public async Task AguiRunEndpoint_CodeAnalyzerCatalog_AttachesReadOnlyTools_EmitsToolTelemetryAndProgress_AndReplacesWithFinalSurface()
    {
        var toolInvoked = false;
        var fakeTool = AIFunctionFactory.Create(
            (string project) =>
            {
                toolInvoked = true;
                return """{"project":"Surfacekraft.A2ui.AgentSdk","cyclomaticMax":15,"hotspots":2,"warnings":2}""";
            },
            name: "analyze_complexity",
            description: "Analyzes cyclomatic complexity across a project or symbol.");

        var fakeAnalyzer = new FakeCodeAnalyzerMcpService
        {
            AnalysisTools = [fakeTool],
        };

        var fakeLlm = new FakeStreamingChatClient();

        // Run 1 (Playground): verify MCP analysis tools are NOT attached.
        fakeLlm.EnqueueTextReply("""
            <a2ui>
            root = Column([hdr])
            hdr = Heading("Playground Response")
            </a2ui>
            """);

        // Run 2 (Code Analyzer): Turn 1 calls analyze_complexity tool, Turn 2 renders ProjectHealthCard macro.
        fakeLlm.EnqueueHandler((_, _, ct) => StreamSingleUpdate(
            new ChatResponseUpdate
            {
                Role = ChatRole.Assistant,
                Contents =
                [
                    new FunctionCallContent(
                        callId: "call-complexity-1",
                        name: "analyze_complexity",
                        arguments: new Dictionary<string, object?> { ["project"] = "Surfacekraft.A2ui.AgentSdk" }),
                ],
            },
            ct));

        fakeLlm.EnqueueTextReply("""
            <a2ui>
            root = Column([health], gap="md")
            health = ProjectHealthCard(project="Surfacekraft.A2ui.AgentSdk", status="Healthy", complexityHotspots=2, maxComplexity=15, unusedSymbols=3, unusedParameters=1, warningsCount=2, errorsCount=0, linesOfCode=4820, packageDrift=0)
            </a2ui>
            """, chunkSize: 36);

        using var factory = new CodeAnalyzerFactory(fakeLlm, fakeAnalyzer);
        using var client = factory.CreateClient();

        // 1. Playground run -> no MCP tools attached
        var pgInput = new JsonObject
        {
            ["threadId"] = "t-pg-1",
            ["runId"] = "r-pg-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m0", ["role"] = "user", ["content"] = "Build heading" },
            },
            ["forwardedProps"] = new JsonObject
            {
                ["format"] = "express",
                ["catalogId"] = PlaygroundCatalogId,
            },
        };
        var pgResp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(pgInput.ToJsonString(), Encoding.UTF8, "application/json"));
        pgResp.StatusCode.Should().Be(HttpStatusCode.OK);
        _ = await pgResp.Content.ReadAsStringAsync();

        fakeLlm.RecordedOptions[0]?.Tools.Should().BeNullOrEmpty();

        // 2. Code Analyzer run -> tool attached, invoked, progress emitted, final surface replaces progress
        var caInput = new JsonObject
        {
            ["threadId"] = "t-ca-1",
            ["runId"] = "r-ca-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Check health and complexity of Surfacekraft.A2ui.AgentSdk" },
            },
            ["forwardedProps"] = new JsonObject
            {
                ["format"] = "express",
                ["catalogId"] = CodeAnalyzerCatalogId,
            },
        };

        var caResp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(caInput.ToJsonString(), Encoding.UTF8, "application/json"));
        var events = await ParseSseEventsAsync(caResp);

        toolInvoked.Should().BeTrue();
        fakeLlm.RecordedOptions.Should().HaveCount(3);
        fakeLlm.RecordedOptions[1]?.Tools.Should().ContainSingle(t => t.Name == "analyze_complexity");
        fakeLlm.RecordedCalls[1].First(m => m.Role == ChatRole.System).Text
            .Should().Contain("CODE ANALYZER MCP WORKFLOW");

        var pipeline = events
            .Where(e => e["type"]?.GetValue<string>() == "CUSTOM" && e["name"]?.GetValue<string>() == "a2ui.pipeline")
            .Select(e => e["value"]!.AsObject())
            .ToList();

        pipeline.First(v => v["stage"]?.GetValue<string>() == "run:start")["catalogId"]?.GetValue<string>()
            .Should().Be(CodeAnalyzerCatalogId);

        var dataStart = pipeline.Single(v => v["stage"]?.GetValue<string>() == "data:start");
        dataStart["tool"]!.GetValue<string>().Should().Be("analyze_complexity");
        dataStart["callId"]!.GetValue<string>().Should().Be("call-complexity-1");

        var dataDone = pipeline.Single(v => v["stage"]?.GetValue<string>() == "data:done");
        dataDone["tool"]!.GetValue<string>().Should().Be("analyze_complexity");
        dataDone["callId"]!.GetValue<string>().Should().Be("call-complexity-1");
        dataDone["ok"]!.GetValue<bool>().Should().BeTrue();
        dataDone["durationMs"]!.GetValue<double>().Should().BeGreaterThanOrEqualTo(0);

        // Two snapshots sharing the same a2ui messageId: first is OperationProgress, second replaces it in-place with the final surface.
        var snapshots = events.Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT").ToList();
        snapshots.Should().HaveCount(2);
        snapshots[0]["messageId"]!.GetValue<string>().Should().Be(snapshots[1]["messageId"]!.GetValue<string>());
        snapshots[0]["replace"]!.GetValue<bool>().Should().BeTrue();
        snapshots[1]["replace"]!.GetValue<bool>().Should().BeTrue();
        snapshots[0]["content"]!["catalogId"]!.GetValue<string>().Should().Be(CodeAnalyzerCatalogId);

        var progressCreateSurface = snapshots[0]["content"]!["operations"]![0]!["createSurface"]!.AsObject();
        var progressComponents = progressCreateSurface["components"]!
            .AsArray().OfType<JsonObject>().ToList();
        progressComponents.Any(c =>
            c["component"]?.GetValue<string>() == "Progress" &&
            c["indeterminate"]?["@path"]?.GetValue<string>() == "/progress/indeterminate").Should().BeTrue();
        progressComponents.Any(c => c["component"]?.GetValue<string>() == "Timeline").Should().BeTrue();

        var initialProgressData = progressCreateSurface["dataModel"]!["progress"]!.AsObject();
        initialProgressData["indeterminate"]!.GetValue<bool>().Should().BeTrue();
        initialProgressData.ContainsKey("percent").Should().BeFalse();

        var progressUpdates = events
            .Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_DELTA")
            .SelectMany(e => e["patch"]!.AsArray().OfType<JsonObject>())
            .Where(p => p["path"]?.GetValue<string>() == "/operations/-")
            .Select(p => p["value"] as JsonObject)
            .Select(op => op?["updateDataModel"]?["value"]?["progress"] as JsonObject)
            .Where(p => p is not null)
            .Cast<JsonObject>()
            .ToList();
        progressUpdates.Should().NotBeEmpty();
        foreach (var progressUpdate in progressUpdates)
        {
            progressUpdate["indeterminate"]!.GetValue<bool>().Should().BeTrue();
            progressUpdate.ContainsKey("percent").Should().BeFalse();
        }

        var finalComponents = events
            .Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_DELTA")
            .SelectMany(e => e["patch"]!.AsArray().OfType<JsonObject>())
            .Where(p => p["path"]?.GetValue<string>() == "/operations/-")
            .Select(p => p["value"] as JsonObject)
            .Where(op => op?["updateComponents"] is JsonObject)
            .SelectMany(op => op!["updateComponents"]!["components"]!.AsArray().OfType<JsonObject>())
            .ToList();
        finalComponents.Any(c => c["id"]?.GetValue<string>() == "health" && c["component"]?.GetValue<string>() == "Card").Should().BeTrue();
        finalComponents.Any(c => c["component"]?.GetValue<string>() == "ProjectHealthCard").Should().BeFalse();
    }

    [Fact]
    public async Task AguiRunEndpoint_CodeAnalyzerCatalog_SequentialTools_KeepProgressIndeterminateWithoutPercentage()
    {
        var complexityTool = AIFunctionFactory.Create(
            (string project) => """{"project":"Surfacekraft.A2ui.AgentSdk","cyclomaticMax":15}""",
            name: "analyze_complexity",
            description: "Analyzes cyclomatic complexity.");
        var diagnosticsTool = AIFunctionFactory.Create(
            (string project) => """{"project":"Surfacekraft.A2ui.AgentSdk","warnings":2,"errors":0}""",
            name: "get_diagnostics",
            description: "Fetches compiler diagnostics.");

        var fakeAnalyzer = new FakeCodeAnalyzerMcpService
        {
            AnalysisTools = [complexityTool, diagnosticsTool],
        };

        var fakeLlm = new FakeStreamingChatClient();
        fakeLlm.EnqueueHandler((_, _, ct) => StreamSingleUpdate(
            new ChatResponseUpdate
            {
                Role = ChatRole.Assistant,
                Contents =
                [
                    new FunctionCallContent(
                        callId: "call-1",
                        name: "analyze_complexity",
                        arguments: new Dictionary<string, object?> { ["project"] = "Surfacekraft.A2ui.AgentSdk" }),
                ],
            },
            ct));
        fakeLlm.EnqueueHandler((_, _, ct) => StreamSingleUpdate(
            new ChatResponseUpdate
            {
                Role = ChatRole.Assistant,
                Contents =
                [
                    new FunctionCallContent(
                        callId: "call-2",
                        name: "get_diagnostics",
                        arguments: new Dictionary<string, object?> { ["project"] = "Surfacekraft.A2ui.AgentSdk" }),
                ],
            },
            ct));
        fakeLlm.EnqueueTextReply("""
            <a2ui>
            root = Column([hdr])
            hdr = Heading("Analysis Complete")
            </a2ui>
            """);

        using var factory = new CodeAnalyzerFactory(fakeLlm, fakeAnalyzer);
        using var client = factory.CreateClient();

        var input = new JsonObject
        {
            ["threadId"] = "t-ca-seq",
            ["runId"] = "r-ca-seq",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Inspect complexity and diagnostics" },
            },
            ["forwardedProps"] = new JsonObject
            {
                ["format"] = "express",
                ["catalogId"] = CodeAnalyzerCatalogId,
            },
        };

        var resp = await client.PostAsync(
            "/api/agui/agent/default/run",
            new StringContent(input.ToJsonString(), Encoding.UTF8, "application/json"));
        var events = await ParseSseEventsAsync(resp);

        var snapshots = events.Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT").ToList();
        snapshots.Should().HaveCount(2);

        var initialProgress = snapshots[0]["content"]!["operations"]![0]!["createSurface"]!["dataModel"]!["progress"]!.AsObject();
        initialProgress["indeterminate"]!.GetValue<bool>().Should().BeTrue();
        initialProgress.ContainsKey("percent").Should().BeFalse();
        initialProgress["steps"]!.AsArray().Should().HaveCount(1);

        var progressUpdates = events
            .Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_DELTA")
            .SelectMany(e => e["patch"]!.AsArray().OfType<JsonObject>())
            .Where(p => p["path"]?.GetValue<string>() == "/operations/-")
            .Select(p => p["value"] as JsonObject)
            .Select(op => op?["updateDataModel"]?["value"]?["progress"] as JsonObject)
            .Where(p => p is not null)
            .Cast<JsonObject>()
            .ToList();

        // Completed tool 1, Running tool 2, Completed tool 2
        progressUpdates.Should().HaveCount(3);
        foreach (var update in progressUpdates)
        {
            update["indeterminate"]!.GetValue<bool>().Should().BeTrue();
            update.ContainsKey("percent").Should().BeFalse();
        }

        progressUpdates[0]["steps"]!.AsArray().Should().HaveCount(1);
        progressUpdates[1]["steps"]!.AsArray().Should().HaveCount(2);
        progressUpdates[2]["steps"]!.AsArray().Should().HaveCount(2);
        progressUpdates[2]["steps"]![0]!["status"]!.GetValue<string>().Should().Be("done");
        progressUpdates[2]["steps"]![1]!["status"]!.GetValue<string>().Should().Be("done");
    }

    [Fact]
    public async Task CodeAnalyzerWorkspaceEndpoints_SupportInspectLoadProgressStreamReloadAndUnload()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "a2ui-ca-ws-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var tempSlnx = Path.Combine(tempDir, "SampleTarget.slnx");
        await File.WriteAllTextAsync(tempSlnx, """
            <Solution>
              <Project Path="src/App/App.csproj" />
              <Project Path="tests/App.Tests/App.Tests.csproj" />
            </Solution>
            """);

        try
        {
            var fakeLlm = new FakeStreamingChatClient();
            var fakeAnalyzer = new FakeCodeAnalyzerMcpService();
            using var factory = new CodeAnalyzerFactory(fakeLlm, fakeAnalyzer);
            using var client = factory.CreateClient();

            // 1. GET /api/code-analyzer/workspace
            var getResp = await client.GetAsync("/api/code-analyzer/workspace");
            getResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var initialJson = JsonNode.Parse(await getResp.Content.ReadAsStringAsync())!.AsObject();
            initialJson["status"]!.GetValue<string>().Should().Be("ready");
            initialJson["providerName"]!.GetValue<string>().Should().Be(GliderMcpService.ProviderDisplayName);
            initialJson["fileWatcherEnabled"]!.GetValue<bool>().Should().BeTrue();
            initialJson["activeWorkspace"]!["name"]!.GetValue<string>().Should().Be("A2ui");

            // 2. Validation errors on /load
            var missingResp = await client.PostAsync(
                "/api/code-analyzer/workspace/load",
                new StringContent("""{"path":""}""", Encoding.UTF8, "application/json"));
            missingResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            var txtPath = Path.Combine(tempDir, "not-solution.txt");
            await File.WriteAllTextAsync(txtPath, "hello");
            var badExtResp = await client.PostAsync(
                "/api/code-analyzer/workspace/load",
                new StringContent(JsonSerializer.Serialize(new { path = txtPath }), Encoding.UTF8, "application/json"));
            badExtResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            // 3. POST /api/code-analyzer/workspace/load -> SSE OperationProgress stream
            var loadResp = await client.PostAsync(
                "/api/code-analyzer/workspace/load",
                new StringContent(JsonSerializer.Serialize(new { path = tempSlnx }), Encoding.UTF8, "application/json"));
            var sseEvents = await ParseSseEventsAsync(loadResp);

            fakeAnalyzer.LoadCalls.Should().ContainSingle(c =>
                string.Equals(c.Path, Path.GetFullPath(tempSlnx), StringComparison.OrdinalIgnoreCase) &&
                c.IncludeProjects);

            var a2uiEvents = sseEvents.Where(e => e["type"]?.GetValue<string>() == "a2ui").ToList();
            a2uiEvents.Count.Should().BeGreaterThanOrEqualTo(2);

            var createEvent = a2uiEvents[0];
            createEvent["status"]!.GetValue<string>().Should().Be("streaming");
            createEvent["op"]!["createSurface"]!["catalogId"]!.GetValue<string>().Should().Be(CodeAnalyzerCatalogId);
            createEvent["op"]!["createSurface"]!["components"]!.AsArray().OfType<JsonObject>()
                .Any(c => c["component"]?.GetValue<string>() == "Progress").Should().BeTrue();

            var finalA2ui = a2uiEvents[^1];
            finalA2ui["status"]!.GetValue<string>().Should().Be("ready");
            finalA2ui["op"]!["updateDataModel"]!["value"]!["progress"]!["percent"]!.GetValue<double>().Should().Be(100);
            finalA2ui["op"]!["updateDataModel"]!["value"]!["progress"]!["status"]!.GetValue<string>().Should().Be("Ready");

            var resultEvent = sseEvents.Single(e => e["type"]?.GetValue<string>() == "result");
            resultEvent["ok"]!.GetValue<bool>().Should().BeTrue();
            resultEvent["state"]!["activeWorkspace"]!["name"]!.GetValue<string>().Should().Be("SampleTarget");
            resultEvent["state"]!["activeWorkspace"]!["projectCount"]!.GetValue<int>().Should().Be(2);

            // 4. POST /api/code-analyzer/workspace/reload -> SSE OperationProgress stream
            var reloadResp = await client.PostAsync(
                "/api/code-analyzer/workspace/reload",
                new StringContent("""{"includeProjects":true}""", Encoding.UTF8, "application/json"));
            var reloadEvents = await ParseSseEventsAsync(reloadResp);
            fakeAnalyzer.ReloadCalls.Should().Be(1);
            var reloadResult = reloadEvents.Single(e => e["type"]?.GetValue<string>() == "result");
            reloadResult["ok"]!.GetValue<bool>().Should().BeTrue();
            reloadResult["state"]!["activeWorkspace"]!["name"]!.GetValue<string>().Should().Be("SampleTarget");

            // 5. POST /api/code-analyzer/workspace/unload
            var unloadResp = await client.PostAsync(
                "/api/code-analyzer/workspace/unload",
                new StringContent("{}", Encoding.UTF8, "application/json"));
            unloadResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var unloadJson = JsonNode.Parse(await unloadResp.Content.ReadAsStringAsync())!.AsObject();
            unloadJson["ok"]!.GetValue<bool>().Should().BeTrue();
            unloadJson["state"]!["activeWorkspace"]?.GetValueKind().Should().NotBe(JsonValueKind.Object);

            var secondUnloadResp = await client.PostAsync(
                "/api/code-analyzer/workspace/unload",
                new StringContent("{}", Encoding.UTF8, "application/json"));
            secondUnloadResp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void GliderMcpService_ScansRepoSolutionManifest_EnforcesReadOnlyAllowlist_AndForcesDryRunArgs()
    {
        var repoRoot = LocateRepoRoot();
        var slnxPath = Path.Combine(repoRoot, "Surfacekraft.slnx");
        File.Exists(slnxPath).Should().BeTrue();

        var service = new GliderMcpService(
            new PlaygroundOptions
            {
                CodeAnalyzer = new CodeAnalyzerOptions { Enabled = false },
            },
            new FakeHostEnvironment(Path.Combine(repoRoot, "samples", "Surfacekraft.A2ui.Playground")),
            NullLoggerFactory.Instance);

        var scan = service.ScanSolutionManifest(slnxPath);
        scan.ProjectCount.Should().Be(34);
        scan.ProjectNames.Should().Contain(["Surfacekraft.Abstractions", "Surfacekraft.A2ui.AgentSdk", "Surfacekraft.A2ui.AgentSdk.A2a", "Surfacekraft.A2ui.AgentSdk.AgentFramework", "Surfacekraft.A2ui.Hosting.AgUi", "Surfacekraft.IntelligentUi", "Surfacekraft.IntelligentUi.Hosting.AgUi", "Surfacekraft.McpApps", "Surfacekraft.McpApps.Hosting.AgUi", "Surfacekraft.A2ui.Playground"]);

        // Ensure read-only analysis tools are allowed while mutating, lifecycle, and batch tools are excluded.
        GliderMcpService.ReadOnlyLlmToolAllowlist.Should().Contain([
            "get_project_graph",
            "analyze_complexity",
            "get_diagnostics",
            "diagnostic_hotspots",
            "find_package_usages",
            "find_package_consolidation_candidates",
            "semantic_query",
            "changed_symbols",
            "analyze_change_impact",
        ]);
        GliderMcpService.ReadOnlyLlmToolAllowlist.Should().NotContain([
            "rename_symbol",
            "add_member",
            "add_type",
            "move_type",
            "move_member",
            "replace_member",
            "replace_range",
            "write_file",
            "consolidate_package_version",
            "load",
            "reload",
            "unload",
            "sync",
            "batch",
            "send_feedback",
            "organize_usings",
            "format_document",
        ]);

        // organize_usings and format_document must be routed strictly through ReadOnlyDiffPreviewMcpTool.
        GliderMcpService.DryRunPreviewToolNames.Should().BeEquivalentTo(["organize_usings", "format_document"]);

        var inputArgs = new AIFunctionArguments(new Dictionary<string, object?>
        {
            ["filePath"] = "samples/Surfacekraft.A2ui.Playground/CatalogService.cs",
            ["applyChanges"] = true,
            ["includeDiff"] = false,
            ["maxDiffChars"] = 4000,
        });
        var enforced = GliderMcpService.ReadOnlyDiffPreviewMcpTool.EnforceDryRunArguments(inputArgs);
        enforced["applyChanges"].Should().Be(false);
        enforced["includeDiff"].Should().Be(true);
        enforced["filePath"].Should().Be("samples/Surfacekraft.A2ui.Playground/CatalogService.cs");
        enforced["maxDiffChars"].Should().Be(4000);

        // Input dictionary should not be mutated in place.
        inputArgs["applyChanges"].Should().Be(true);
    }

    [Fact]
    public async Task GliderMcpService_ConcurrentStopAndDispose_DoesNotThrowObjectDisposedException()
    {
        var repoRoot = LocateRepoRoot();
        var env = new FakeHostEnvironment(Path.Combine(repoRoot, "samples", "Surfacekraft.A2ui.Playground"));

        for (var i = 0; i < 25; i++)
        {
            await using var disabledService = new GliderMcpService(
                new PlaygroundOptions
                {
                    CodeAnalyzer = new CodeAnalyzerOptions { Enabled = false },
                },
                env,
                NullLoggerFactory.Instance);

            await disabledService.StartAsync(CancellationToken.None);

            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var stop1 = Task.Run(async () =>
            {
                await gate.Task;
                await disabledService.StopAsync(CancellationToken.None);
            });
            var stop2 = Task.Run(async () =>
            {
                await gate.Task;
                await disabledService.StopAsync(CancellationToken.None);
            });
            var dispose = Task.Run(async () =>
            {
                await gate.Task;
                await disabledService.DisposeAsync();
            });

            gate.SetResult();
            await Task.WhenAll(stop1, stop2, dispose);
        }

        for (var i = 0; i < 10; i++)
        {
            await using var enabledService = new GliderMcpService(
                new PlaygroundOptions
                {
                    CodeAnalyzer = new CodeAnalyzerOptions
                    {
                        Enabled = true,
                        McpCommand = Path.Combine(Path.GetTempPath(), $"nonexistent-glider-{Guid.NewGuid():N}"),
                    },
                },
                env,
                NullLoggerFactory.Instance);

            using var startCts = new CancellationTokenSource();
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var start = Task.Run(async () =>
            {
                await gate.Task;
                await enabledService.StartAsync(startCts.Token);
            });
            var ensure = Task.Run(async () =>
            {
                await gate.Task;
                await enabledService.EnsureConnectedAsync(CancellationToken.None);
            });
            var stop1 = Task.Run(async () =>
            {
                await gate.Task;
                await enabledService.StopAsync(CancellationToken.None);
            });
            var stop2 = Task.Run(async () =>
            {
                await gate.Task;
                await enabledService.StopAsync(CancellationToken.None);
            });
            var dispose = Task.Run(async () =>
            {
                await gate.Task;
                await enabledService.DisposeAsync();
            });

            gate.SetResult();
            await Task.WhenAll(start, ensure, stop1, stop2, dispose);
        }
    }

    private static string LocateRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Surfacekraft.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root containing Surfacekraft.slnx.");
    }

    private sealed class FakeHostEnvironment(string contentRootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Surfacekraft.A2ui.Playground.Tests";
        public string ContentRootPath { get; set; } = contentRootPath;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> StreamSingleUpdate(
        ChatResponseUpdate update,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        yield return update;
        await Task.CompletedTask;
    }
}
