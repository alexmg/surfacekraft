using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using A2UI.AgentSdk.Processor;
using A2UI.Hosting.AGUI;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace A2uiPlayground.Sample.Tests;

public sealed class CodeLensPlaygroundTests
{
    private const string PlaygroundCatalogId = CatalogService.PlaygroundCatalogId;
    private const string CodeLensCatalogId = CatalogService.CodeLensCatalogId;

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

    private sealed class FakeCodeLensService : IRoslynCodeLensService
    {
        private readonly Dictionary<string, CodeLensSolutionInfo> _solutions = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _trustedPaths = new(StringComparer.OrdinalIgnoreCase);
        private int _pollCount;

        public FakeCodeLensService(string? initialSolutionPath = null)
        {
            var defPath = initialSolutionPath ?? Path.GetFullPath("repo/a2ui-agent-dotnet.slnx");
            _trustedPaths.Add(Path.GetDirectoryName(defPath) ?? defPath);
            _solutions["a2ui-agent-dotnet.slnx"] = new CodeLensSolutionInfo(
                Name: "a2ui-agent-dotnet",
                Path: defPath,
                IsActive: true,
                IsTrusted: true,
                ProjectCount: 14,
                Projects: ["A2UI.AgentSdk", "A2UI.Extensions.AI", "A2UI.Hosting.AGUI", "A2UI.Playground"]);
            ActiveSolutionPath = defPath;
        }

        public CodeLensConnectionStatus Status { get; set; } = CodeLensConnectionStatus.Ready;
        public string? StatusMessage { get; set; } = "Connected";
        public string? ActiveSolutionPath { get; set; }
        public IReadOnlyList<AIFunction> AnalysisTools { get; set; } = [];

        public List<string> LoadCalls { get; } = [];
        public List<(string Path, string Scope)> TrustCalls { get; } = [];
        public bool FailNextOperation { get; set; }
        public string? FailOperationMessage { get; set; }

        public Task EnsureConnectedAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<CodeLensSolutionState> GetSolutionStateAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(BuildState());

        public Task<CodeLensTaskStartResult> StartLoadSolutionAsync(
            string path,
            IReadOnlyList<string>? include = null,
            IReadOnlyList<string>? rootProjects = null,
            CancellationToken cancellationToken = default)
        {
            LoadCalls.Add(path);
            if (FailNextOperation)
            {
                FailNextOperation = false;
                return Task.FromResult(new CodeLensTaskStartResult(
                    Started: false,
                    TaskId: null,
                    Error: FailOperationMessage ?? "Simulated start failure.",
                    State: BuildState()));
            }

            _pollCount = 0;
            var fileName = Path.GetFileName(path);
            var scan = ScanSolutionManifest(path);
            foreach (var key in _solutions.Keys.ToList())
            {
                _solutions[key] = _solutions[key] with { IsActive = false };
            }

            _solutions[fileName] = new CodeLensSolutionInfo(
                Name: Path.GetFileNameWithoutExtension(path),
                Path: Path.GetFullPath(path),
                IsActive: true,
                IsTrusted: false,
                ProjectCount: scan.ProjectCount > 0 ? scan.ProjectCount : 2,
                Projects: scan.ProjectNames);
            ActiveSolutionPath = Path.GetFullPath(path);

            return Task.FromResult(new CodeLensTaskStartResult(
                Started: true,
                TaskId: "task-load-42",
                Error: null,
                State: BuildState()));
        }

        public Task<CodeLensTaskPollResult> GetTaskStatusAsync(
            string taskId,
            int waitSeconds = 1,
            CancellationToken cancellationToken = default)
        {
            _pollCount++;
            if (_pollCount == 1)
            {
                return Task.FromResult(new CodeLensTaskPollResult(
                    Status: "Running",
                    ElapsedMs: 650,
                    LoadedProjects: 1,
                    TotalProjects: 2,
                    Message: "Loading MSBuild projects",
                    Error: null,
                    IsTrusted: false));
            }

            return Task.FromResult(new CodeLensTaskPollResult(
                Status: "Succeeded",
                ElapsedMs: 1450,
                LoadedProjects: 2,
                TotalProjects: 2,
                Message: "Loaded cleanly",
                Error: null,
                IsTrusted: false));
        }

        public Task<CodeLensOperationResult> SetActiveSolutionAsync(string nameOrPath, CancellationToken cancellationToken = default)
        {
            var match = _solutions.Values.FirstOrDefault(s =>
                string.Equals(s.Name, nameOrPath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s.Path, nameOrPath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetFileName(s.Path), nameOrPath, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                return Task.FromResult(new CodeLensOperationResult(false, $"Unknown solution: {nameOrPath}", BuildState()));
            }

            foreach (var key in _solutions.Keys.ToList())
            {
                var item = _solutions[key];
                _solutions[key] = item with { IsActive = string.Equals(item.Path, match.Path, StringComparison.OrdinalIgnoreCase) };
            }

            ActiveSolutionPath = match.Path;
            return Task.FromResult(new CodeLensOperationResult(true, null, BuildState()));
        }

        public Task<CodeLensOperationResult> UnloadSolutionAsync(string nameOrPath, CancellationToken cancellationToken = default)
        {
            var kvp = _solutions.FirstOrDefault(kv =>
                string.Equals(kv.Value.Name, nameOrPath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(kv.Value.Path, nameOrPath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(kv.Key, nameOrPath, StringComparison.OrdinalIgnoreCase));
            if (kvp.Key is null)
            {
                return Task.FromResult(new CodeLensOperationResult(false, $"Not loaded: {nameOrPath}", BuildState()));
            }

            _solutions.Remove(kvp.Key);
            if (string.Equals(ActiveSolutionPath, kvp.Value.Path, StringComparison.OrdinalIgnoreCase))
            {
                var fallback = _solutions.Values.FirstOrDefault();
                ActiveSolutionPath = fallback?.Path;
                if (fallback is not null)
                {
                    var fKey = _solutions.First(x => x.Value.Path == fallback.Path).Key;
                    _solutions[fKey] = fallback with { IsActive = true };
                }
            }

            return Task.FromResult(new CodeLensOperationResult(true, null, BuildState()));
        }

        public Task<CodeLensOperationResult> TrustSolutionAsync(string path, string scope = "session", CancellationToken cancellationToken = default)
        {
            TrustCalls.Add((path, scope));
            var full = Path.GetFullPath(path);
            _trustedPaths.Add(full);
            foreach (var key in _solutions.Keys.ToList())
            {
                var item = _solutions[key];
                if (string.Equals(item.Path, full, StringComparison.OrdinalIgnoreCase))
                {
                    _solutions[key] = item with { IsTrusted = true };
                }
            }

            return Task.FromResult(new CodeLensOperationResult(true, null, BuildState()));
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

        private CodeLensSolutionState BuildState()
        {
            var list = _solutions.Values.ToList();
            var active = list.FirstOrDefault(s => s.IsActive);
            return new CodeLensSolutionState(
                Status: Status,
                StatusMessage: StatusMessage,
                DefaultSolutionPath: list.FirstOrDefault()?.Path,
                ActiveSolution: active,
                Solutions: list,
                TrustedPaths: _trustedPaths.ToList());
        }
    }

    private sealed class CodeLensFactory(
        FakeStreamingChatClient chatClient,
        FakeCodeLensService codeLensService)
        : WebApplicationFactory<A2uiPlaygroundAgent>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("OPENAI_ENDPOINT", "https://example.invalid/v1");
            builder.UseSetting("OPENAI_MODEL", "gpt-codelens-test");
            builder.UseSetting("OPENAI_API_KEY", "test-key");
            builder.UseSetting("PLAYGROUND_FRONTEND_URL", "http://127.0.0.1:3199");
            builder.UseSetting("CODELENS_ENABLED", "false");

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IChatClient>();
                services.AddSingleton<IChatClient>(sp => chatClient
                    .AsBuilder()
                    .UseFunctionInvocation(configure: fi => fi.MaximumIterationsPerRequest = 12)
                    .Build(sp));

                services.RemoveAll<IRoslynCodeLensService>();
                services.AddSingleton<IRoslynCodeLensService>(codeLensService);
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
    public async Task CatalogEndpoint_And_CatalogService_ExposeAndResolveCodeLensCatalog()
    {
        var fakeLlm = new FakeStreamingChatClient();
        var fakeCodeLens = new FakeCodeLensService();
        using var factory = new CodeLensFactory(fakeLlm, fakeCodeLens);
        using var client = factory.CreateClient();

        var resp = await client.GetAsync("/api/catalog");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = JsonNode.Parse(await resp.Content.ReadAsStringAsync())!.AsObject();

        var catalogs = body["catalogs"]!.AsArray().OfType<JsonObject>().ToList();
        catalogs.Select(c => c["id"]!.GetValue<string>()).Should().Contain([
            "playground-inference",
            "playground-transport",
            "codelens-inference",
            "codelens-transport",
            "basic-v10",
        ]);

        var clInference = catalogs.Single(c => c["id"]!.GetValue<string>() == "codelens-inference");
        clInference["catalogId"]!.GetValue<string>().Should().Be(CodeLensCatalogId);
        clInference["macroCount"]!.GetValue<int>().Should().Be(6);
        clInference["componentCount"]!.GetValue<int>().Should().Be(122);
        clInference["prompts"]?["express"]?["chars"]?.GetValue<int>().Should().BeGreaterThan(100);
        clInference["prompts"]?["express"]?["snippet"]?.GetValue<string>().Should().Contain("ProjectHealthCard");
        clInference["prompts"]?["json"]?["snippet"]?.GetValue<string>().Should().Contain("SymbolCard");

        var clComponents = clInference["components"]!.AsArray()
            .OfType<JsonObject>()
            .Select(c => c["name"]!.GetValue<string>())
            .ToHashSet(StringComparer.Ordinal);
        clComponents.Should().Contain(["SymbolCard", "DependencyGraph", "DiagnosticList", "HierarchyTree", "ApiDiffList"]);
        clComponents.Should().Contain(["OperationProgress", "ProjectHealthCard", "ComplexityHotspot", "DiBindingCard", "TestGapActionCard", "McpErrorNotice"]);
        clComponents.Should().NotContain(["FlightCard", "ProductCard", "WeatherReport", "RouteMap"]);

        var clTransport = catalogs.Single(c => c["id"]!.GetValue<string>() == "codelens-transport");
        clTransport["componentCount"]!.GetValue<int>().Should().Be(116);
        clTransport["macroCount"]!.GetValue<int>().Should().Be(0);
        clTransport["prunedComponents"]!.AsArray().Select(n => n!.GetValue<string>())
            .Should().Contain(["OperationProgress", "ProjectHealthCard", "McpErrorNotice"]);

        var catalogService = factory.Services.GetRequiredService<CatalogService>();
        catalogService.ResolveProfile(CodeLensCatalogId).CatalogId.Should().Be(CodeLensCatalogId);
        catalogService.ResolveProfile("roslyn-codelens").CatalogId.Should().Be(CodeLensCatalogId);
        catalogService.ResolveProfile("playground").CatalogId.Should().Be(PlaygroundCatalogId);
        catalogService.ResolveProfile(null).CatalogId.Should().Be(PlaygroundCatalogId);
    }

    [Fact]
    public void CodeLensMacros_ExpandOperationProgressWithReactiveBindingsAndAllAnalysisMacros()
    {
        var fakeLlm = new FakeStreamingChatClient();
        var fakeCodeLens = new FakeCodeLensService();
        using var factory = new CodeLensFactory(fakeLlm, fakeCodeLens);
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
            c["value"]?["@path"]?.GetValue<string>() == "/progress/percent").Should().BeTrue();
        components.Any(c =>
            c["component"]?.GetValue<string>() == "Timeline" &&
            c["items"]?["@path"]?.GetValue<string>() == "/progress/steps").Should().BeTrue();
        dataModel["progress"]?["percent"]?.GetValue<double>().Should().Be(42);
        dataModel["progress"]?["status"]?.GetValue<string>().Should().Be("Loading");

        var createMacros = new JsonObject
        {
            ["version"] = A2uiSurfaceEmitter.A2uiVersion,
            ["createSurface"] = new JsonObject
            {
                ["surfaceId"] = "macros-test",
                ["catalogId"] = CodeLensCatalogId,
                ["components"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["id"] = "root",
                        ["component"] = "Column",
                        ["children"] = new JsonArray("ph1", "ch1", "di1", "tg1", "err1"),
                    },
                    new JsonObject
                    {
                        ["id"] = "ph1",
                        ["component"] = "ProjectHealthCard",
                        ["project"] = "A2UI.AgentSdk",
                        ["status"] = "Warning",
                        ["complexityHotspots"] = 3,
                        ["largeClasses"] = 1,
                        ["namingViolations"] = 0,
                        ["unusedSymbols"] = 2,
                        ["reflectionUsages"] = 1,
                        ["asyncViolations"] = 0,
                        ["disposableMisuse"] = 0,
                    },
                    new JsonObject
                    {
                        ["id"] = "ch1",
                        ["component"] = "ComplexityHotspot",
                        ["symbol"] = "MacroExpander.Expand",
                        ["cyclomatic"] = 18,
                        ["cognitive"] = 24,
                        ["nestingDepth"] = 4,
                        ["file"] = "MacroExpander.cs",
                        ["line"] = 92,
                    },
                    new JsonObject
                    {
                        ["id"] = "di1",
                        ["component"] = "DiBindingCard",
                        ["service"] = "IRoslynCodeLensService",
                        ["implementation"] = "RoslynCodeLensMcpService",
                        ["lifetime"] = "Singleton",
                    },
                    new JsonObject
                    {
                        ["id"] = "tg1",
                        ["component"] = "TestGapActionCard",
                        ["symbol"] = "CatalogService.ResolveProfile",
                        ["cyclomatic"] = 9,
                        ["summary"] = "Uncovered branching helper.",
                    },
                    new JsonObject
                    {
                        ["id"] = "err1",
                        ["component"] = "McpErrorNotice",
                        ["code"] = "SolutionNotTrusted",
                        ["title"] = "Trust required",
                        ["message"] = "Approve analyzers in UI.",
                    },
                },
            },
        };

        var expanded = catalogService.CodeLens.MacroExpander.TransformToTransport([createMacros]);
        var (expandedComps, _) = A2uiSurfaceStateExtractor.ExtractSurfaceState(expanded);
        var unexpanded = expandedComps
            .Where(c => CodeLensMacros.ExpandedMacroNames.Contains(c["component"]?.GetValue<string>() ?? ""))
            .Select(c => $"{c["id"]?.GetValue<string>()}:{c["component"]?.GetValue<string>()}")
            .ToList();
        unexpanded.Should().BeEmpty();
        expandedComps.Any(c => c["id"]?.GetValue<string>() == "ph1" && c["component"]?.GetValue<string>() == "Card").Should().BeTrue();
        expandedComps.Any(c => c["id"]?.GetValue<string>() == "ch1" && c["component"]?.GetValue<string>() == "Card").Should().BeTrue();
        expandedComps.Any(c => c["id"]?.GetValue<string>() == "di1" && c["component"]?.GetValue<string>() == "Card").Should().BeTrue();
        expandedComps.Any(c => c["id"]?.GetValue<string>() == "tg1" && c["component"]?.GetValue<string>() == "Card").Should().BeTrue();
        expandedComps.Any(c => c["id"]?.GetValue<string>() == "err1" && c["component"]?.GetValue<string>() == "Card").Should().BeTrue();
        expandedComps.Any(c => c["id"]!.GetValue<string>().StartsWith("err1__", StringComparison.Ordinal) && c["component"]?.GetValue<string>() == "Alert").Should().BeTrue();
    }

    [Fact]
    public async Task CSharpAndExpressEndpoints_ResolveCodeLensCatalogAndFormatCodeLensComponents()
    {
        var fakeLlm = new FakeStreamingChatClient();
        var fakeCodeLens = new FakeCodeLensService();
        using var factory = new CodeLensFactory(fakeLlm, fakeCodeLens);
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
                        ["surfaceId"] = "cl-inspect-1",
                        ["catalogId"] = CodeLensCatalogId,
                        ["components"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["id"] = "sym-1",
                                ["component"] = "SymbolCard",
                                ["name"] = "A2uiChatClient",
                                ["kind"] = "class",
                                ["project"] = "A2UI.Extensions.AI",
                            },
                            new JsonObject
                            {
                                ["id"] = "diag-1",
                                ["component"] = "DiagnosticList",
                                ["diagnostics"] = new JsonArray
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
            "/api/csharp?catalogId=roslyn-codelens",
            new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));
        csharpResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var csharpJson = JsonNode.Parse(await csharpResp.Content.ReadAsStringAsync())!.AsObject();
        var code = csharpJson["code"]!.GetValue<string>();
        code.Should().Contain("CodeLensCatalog.SymbolCard(");
        code.Should().Contain("CodeLensCatalog.DiagnosticList(");
        code.Should().Contain("CodeLensCatalog.BuildSurfaceMessages(\"cl-inspect-1\", root)");

        var expressResp = await client.PostAsync(
            $"/api/express?catalogId={Uri.EscapeDataString(CodeLensCatalogId)}",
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
    public async Task AguiRunEndpoint_CodeLensCatalog_AttachesReadOnlyTools_EmitsToolTelemetryAndProgress_AndReplacesWithFinalSurface()
    {
        var toolInvoked = false;
        var fakeTool = AIFunctionFactory.Create(
            (string project) =>
            {
                toolInvoked = true;
                return """{"project":"A2UI.AgentSdk","complexityHotspots":2,"largeClasses":1}""";
            },
            name: "get_project_health",
            description: "Gets project health metrics.");

        var fakeCodeLens = new FakeCodeLensService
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

        // Run 2 (CodeLens): Turn 1 calls tool, Turn 2 renders ProjectHealthCard macro.
        fakeLlm.EnqueueHandler((_, _, ct) => StreamSingleUpdate(
            new ChatResponseUpdate
            {
                Role = ChatRole.Assistant,
                Contents =
                [
                    new FunctionCallContent(
                        callId: "call-health-1",
                        name: "get_project_health",
                        arguments: new Dictionary<string, object?> { ["project"] = "A2UI.AgentSdk" }),
                ],
            },
            ct));

        fakeLlm.EnqueueTextReply("""
            <a2ui>
            root = Column([health], gap="md")
            health = ProjectHealthCard(project="A2UI.AgentSdk", status="Healthy", complexityHotspots=2, largeClasses=1, namingViolations=0, unusedSymbols=3, reflectionUsages=0, asyncViolations=0, disposableMisuse=0)
            </a2ui>
            """, chunkSize: 36);

        using var factory = new CodeLensFactory(fakeLlm, fakeCodeLens);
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
            "/api/copilotkit/agent/default/run",
            new StringContent(pgInput.ToJsonString(), Encoding.UTF8, "application/json"));
        pgResp.StatusCode.Should().Be(HttpStatusCode.OK);
        _ = await pgResp.Content.ReadAsStringAsync();

        fakeLlm.RecordedOptions[0]?.Tools.Should().BeNullOrEmpty();

        // 2. CodeLens run -> tool attached, invoked, progress emitted, final surface replaces progress
        var clInput = new JsonObject
        {
            ["threadId"] = "t-cl-1",
            ["runId"] = "r-cl-1",
            ["messages"] = new JsonArray
            {
                new JsonObject { ["id"] = "m1", ["role"] = "user", ["content"] = "Check health of A2UI.AgentSdk" },
            },
            ["forwardedProps"] = new JsonObject
            {
                ["format"] = "express",
                ["catalogId"] = CodeLensCatalogId,
            },
        };

        var clResp = await client.PostAsync(
            "/api/copilotkit/agent/default/run",
            new StringContent(clInput.ToJsonString(), Encoding.UTF8, "application/json"));
        var events = await ParseSseEventsAsync(clResp);

        toolInvoked.Should().BeTrue();
        fakeLlm.RecordedOptions.Should().HaveCount(3);
        fakeLlm.RecordedOptions[1]?.Tools.Should().ContainSingle(t => t.Name == "get_project_health");
        fakeLlm.RecordedCalls[1].First(m => m.Role == ChatRole.System).Text
            .Should().Contain("ROSLYN CODELENS MCP WORKFLOW");

        var pipeline = events
            .Where(e => e["type"]?.GetValue<string>() == "CUSTOM" && e["name"]?.GetValue<string>() == "a2ui.pipeline")
            .Select(e => e["value"]!.AsObject())
            .ToList();

        pipeline.First(v => v["stage"]?.GetValue<string>() == "run:start")["catalogId"]?.GetValue<string>()
            .Should().Be(CodeLensCatalogId);

        var dataStart = pipeline.Single(v => v["stage"]?.GetValue<string>() == "data:start");
        dataStart["tool"]!.GetValue<string>().Should().Be("get_project_health");
        dataStart["callId"]!.GetValue<string>().Should().Be("call-health-1");

        var dataDone = pipeline.Single(v => v["stage"]?.GetValue<string>() == "data:done");
        dataDone["tool"]!.GetValue<string>().Should().Be("get_project_health");
        dataDone["callId"]!.GetValue<string>().Should().Be("call-health-1");
        dataDone["ok"]!.GetValue<bool>().Should().BeTrue();
        dataDone["durationMs"]!.GetValue<double>().Should().BeGreaterThanOrEqualTo(0);

        // Two snapshots sharing the same genui messageId: first is OperationProgress, second replaces it in-place with the final surface.
        var snapshots = events.Where(e => e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT").ToList();
        snapshots.Should().HaveCount(2);
        snapshots[0]["messageId"]!.GetValue<string>().Should().Be(snapshots[1]["messageId"]!.GetValue<string>());
        snapshots[0]["replace"]!.GetValue<bool>().Should().BeTrue();
        snapshots[1]["replace"]!.GetValue<bool>().Should().BeTrue();
        snapshots[0]["content"]!["catalogId"]!.GetValue<string>().Should().Be(CodeLensCatalogId);

        var progressComponents = snapshots[0]["content"]!["operations"]![0]!["createSurface"]!["components"]!
            .AsArray().OfType<JsonObject>().ToList();
        progressComponents.Any(c => c["component"]?.GetValue<string>() == "Progress").Should().BeTrue();
        progressComponents.Any(c => c["component"]?.GetValue<string>() == "Timeline").Should().BeTrue();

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
    public async Task CodeLensSolutionEndpoints_SupportListLoadProgressStreamSwitchUnloadAndTrust()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "a2ui-cl-sln-" + Guid.NewGuid().ToString("N"));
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
            var fakeCodeLens = new FakeCodeLensService();
            using var factory = new CodeLensFactory(fakeLlm, fakeCodeLens);
            using var client = factory.CreateClient();

            // 1. GET /api/codelens/solutions
            var getResp = await client.GetAsync("/api/codelens/solutions");
            getResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var initialJson = JsonNode.Parse(await getResp.Content.ReadAsStringAsync())!.AsObject();
            initialJson["status"]!.GetValue<string>().Should().Be("ready");
            initialJson["activeSolution"]!["name"]!.GetValue<string>().Should().Be("a2ui-agent-dotnet");

            // 2. Validation errors on /load
            var missingResp = await client.PostAsync(
                "/api/codelens/solutions/load",
                new StringContent("""{"path":""}""", Encoding.UTF8, "application/json"));
            missingResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            var txtPath = Path.Combine(tempDir, "not-solution.txt");
            await File.WriteAllTextAsync(txtPath, "hello");
            var badExtResp = await client.PostAsync(
                "/api/codelens/solutions/load",
                new StringContent(JsonSerializer.Serialize(new { path = txtPath }), Encoding.UTF8, "application/json"));
            badExtResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            // 3. POST /api/codelens/solutions/load -> SSE OperationProgress stream
            var loadResp = await client.PostAsync(
                "/api/codelens/solutions/load",
                new StringContent(JsonSerializer.Serialize(new { path = tempSlnx }), Encoding.UTF8, "application/json"));
            var sseEvents = await ParseSseEventsAsync(loadResp);

            fakeCodeLens.LoadCalls.Should().ContainSingle(p => string.Equals(p, Path.GetFullPath(tempSlnx), StringComparison.OrdinalIgnoreCase));

            var a2uiEvents = sseEvents.Where(e => e["type"]?.GetValue<string>() == "a2ui").ToList();
            a2uiEvents.Count.Should().BeGreaterThanOrEqualTo(3);

            var createEvent = a2uiEvents[0];
            createEvent["status"]!.GetValue<string>().Should().Be("streaming");
            createEvent["op"]!["createSurface"]!["catalogId"]!.GetValue<string>().Should().Be(CodeLensCatalogId);
            createEvent["op"]!["createSurface"]!["components"]!.AsArray().OfType<JsonObject>()
                .Any(c => c["component"]?.GetValue<string>() == "Progress").Should().BeTrue();

            var intermediateUpdate = a2uiEvents[1];
            intermediateUpdate["status"]!.GetValue<string>().Should().Be("streaming");
            intermediateUpdate["op"]!["updateDataModel"]!["value"]!["progress"]!["status"]!.GetValue<string>()
                .Should().Be("Loading");

            var finalA2ui = a2uiEvents[^1];
            finalA2ui["status"]!.GetValue<string>().Should().Be("ready");
            finalA2ui["op"]!["updateDataModel"]!["value"]!["progress"]!["percent"]!.GetValue<double>().Should().Be(100);
            finalA2ui["op"]!["updateDataModel"]!["value"]!["progress"]!["status"]!.GetValue<string>().Should().Be("Untrusted");

            var resultEvent = sseEvents.Single(e => e["type"]?.GetValue<string>() == "result");
            resultEvent["ok"]!.GetValue<bool>().Should().BeTrue();
            resultEvent["state"]!["activeSolution"]!["name"]!.GetValue<string>().Should().Be("SampleTarget");
            resultEvent["state"]!["activeSolution"]!["isTrusted"]!.GetValue<bool>().Should().BeFalse();

            // 4. POST /api/codelens/solutions/trust (only after explicit UI confirmation)
            var trustResp = await client.PostAsync(
                "/api/codelens/solutions/trust",
                new StringContent(JsonSerializer.Serialize(new { path = tempSlnx, scope = "session" }), Encoding.UTF8, "application/json"));
            trustResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var trustJson = JsonNode.Parse(await trustResp.Content.ReadAsStringAsync())!.AsObject();
            trustJson["ok"]!.GetValue<bool>().Should().BeTrue();
            trustJson["state"]!["activeSolution"]!["isTrusted"]!.GetValue<bool>().Should().BeTrue();
            fakeCodeLens.TrustCalls.Should().ContainSingle(c => c.Scope == "session");

            // 5. POST /api/codelens/solutions/active -> switch back to a2ui-agent-dotnet
            var switchResp = await client.PostAsync(
                "/api/codelens/solutions/active",
                new StringContent("""{"nameOrPath":"a2ui-agent-dotnet"}""", Encoding.UTF8, "application/json"));
            switchResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var switchJson = JsonNode.Parse(await switchResp.Content.ReadAsStringAsync())!.AsObject();
            switchJson["state"]!["activeSolution"]!["name"]!.GetValue<string>().Should().Be("a2ui-agent-dotnet");

            // 6. POST /api/codelens/solutions/unload
            var unloadResp = await client.PostAsync(
                "/api/codelens/solutions/unload",
                new StringContent("""{"nameOrPath":"SampleTarget"}""", Encoding.UTF8, "application/json"));
            unloadResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var unloadJson = JsonNode.Parse(await unloadResp.Content.ReadAsStringAsync())!.AsObject();
            unloadJson["state"]!["solutions"]!.AsArray().Should().HaveCount(1);

            var missingUnloadResp = await client.PostAsync(
                "/api/codelens/solutions/unload",
                new StringContent("""{"nameOrPath":"DoesNotExist"}""", Encoding.UTF8, "application/json"));
            missingUnloadResp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void RoslynCodeLensMcpService_ScansRepoSolutionManifestAndEnforcesReadOnlyToolAllowlist()
    {
        var repoRoot = LocateRepoRoot();
        var slnxPath = Path.Combine(repoRoot, "a2ui-agent-dotnet.slnx");
        File.Exists(slnxPath).Should().BeTrue();

        var service = new RoslynCodeLensMcpService(
            new PlaygroundOptions
            {
                CodeLens = new CodeLensOptions { Enabled = false },
            },
            new FakeHostEnvironment(Path.Combine(repoRoot, "samples", "A2UI.Playground")),
            NullLoggerFactory.Instance);

        var scan = service.ScanSolutionManifest(slnxPath);
        scan.ProjectCount.Should().Be(14);
        scan.ProjectNames.Should().Contain(["A2UI.AgentSdk", "A2UI.Hosting.AGUI", "A2UI.Playground"]);

        // Ensure mutating refactoring & workspace-trust tools are never in the LLM allowlist.
        RoslynCodeLensMcpService.ReadOnlyLlmToolAllowlist.Should().Contain(["get_project_health", "get_diagnostics", "generate_test_skeleton"]);
        RoslynCodeLensMcpService.ReadOnlyLlmToolAllowlist.Should().NotContain([
            "apply_code_action",
            "rename_symbol",
            "change_signature",
            "trust_solution",
            "revoke_trust",
            "rebuild_solution",
            "load_solution",
            "unload_solution",
            "set_active_solution",
        ]);
    }

    private static string LocateRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "a2ui-agent-dotnet.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root containing a2ui-agent-dotnet.slnx.");
    }

    private sealed class FakeHostEnvironment(string contentRootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "A2uiPlayground.Sample.Tests";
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
