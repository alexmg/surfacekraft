using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Surfacekraft.A2ui.Playground.Agent;
using Surfacekraft.A2ui.Playground.Catalogs;
using Surfacekraft.A2ui.Playground.CodeAnalyzer;
using Surfacekraft.A2ui.Playground.Mcp;

namespace Surfacekraft.A2ui.Playground.Tests;

public sealed class McpPlaygroundTests
{
    private const string PlaygroundCatalogId = CatalogService.PlaygroundCatalogId;
    private const string CodeAnalyzerCatalogId = CatalogService.CodeAnalyzerCatalogId;

    private sealed class FakeMcpClientHandle(
        IReadOnlyList<McpDiscoveredTool> tools,
        Action? onDispose = null,
        IReadOnlyList<string>? warnings = null) : IMcpClientHandle
    {
        public bool Disposed { get; private set; }
        public IReadOnlyList<McpDiscoveredTool> Tools => tools;
        public IReadOnlyList<string> Warnings => warnings ?? [];

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            onDispose?.Invoke();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakeMcpClientFactory : IMcpClientFactory
    {
        public List<(McpServerDefinition Def, IReadOnlyDictionary<string, string> Env, IReadOnlyDictionary<string, string> Headers)> ConnectCalls { get; } = [];
        public Func<McpServerDefinition, IReadOnlyDictionary<string, string>, IReadOnlyDictionary<string, string>, IReadOnlyList<string>, CancellationToken, Task<IMcpClientHandle>> Handler { get; set; }

        public FakeMcpClientFactory()
        {
            Handler = (def, _, _, warnings, _) => Task.FromResult<IMcpClientHandle>(new FakeMcpClientHandle(
            [
                new McpDiscoveredTool(
                    Name: "echo",
                    Title: "Echo",
                    Description: $"Echo tool on {def.Name}",
                    ReadOnlyHint: true,
                    DestructiveHint: false,
                    IdempotentHint: true,
                    OpenWorldHint: false,
                    Function: AIFunctionFactory.Create((string text) => $"echo:{text}", "echo", $"Echo tool on {def.Name}")),
            ],
            warnings: warnings));
        }

        public Task<IMcpClientHandle> ConnectAsync(
            McpServerDefinition definition,
            TimeSpan connectTimeout,
            TimeSpan toolTimeout,
            CancellationToken cancellationToken = default)
        {
            var unresolved = new HashSet<string>(StringComparer.Ordinal);
            var resolvedEnv = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (k, v) in definition.Env)
            {
                resolvedEnv[k] = McpSecretHelper.ExpandEnvironmentVariables(v, unresolved);
            }

            var resolvedHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (k, v) in definition.Headers)
            {
                resolvedHeaders[k] = McpSecretHelper.ExpandEnvironmentVariables(v, unresolved);
            }

            var warnings = unresolved
                .OrderBy(v => v, StringComparer.Ordinal)
                .Select(v => $"Environment variable '${{{v}}}' is not set in the backend process.")
                .ToList();

            ConnectCalls.Add((definition, resolvedEnv, resolvedHeaders));
            return Handler(definition, resolvedEnv, resolvedHeaders, warnings, cancellationToken);
        }
    }

    private sealed class FakeStreamingChatClient : IChatClient
    {
        private readonly Queue<Func<IReadOnlyList<ChatMessage>, ChatOptions?, CancellationToken, IAsyncEnumerable<ChatResponseUpdate>>> _handlers = new();

        public List<IReadOnlyList<ChatMessage>> RecordedCalls { get; } = [];
        public List<ChatOptions?> RecordedOptions { get; } = [];

        public void EnqueueTextReply(string reply, int chunkSize = 40)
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

    private sealed class FakeGliderService : ICodeAnalyzerMcpService
    {
        public CodeAnalyzerConnectionStatus Status { get; set; } = CodeAnalyzerConnectionStatus.Ready;
        public string? StatusMessage { get; set; } = "Connected to Glider Roslyn MCP";
        public string? ActiveWorkspacePath { get; set; } = Path.GetFullPath("repo/Surfacekraft.slnx");
        public string? DefaultSolutionPath { get; set; } = Path.GetFullPath("repo/Surfacekraft.slnx");
        public bool FileWatcherEnabled { get; set; } = true;
        public string? FileWatcherState { get; set; } = "Active";
        public IReadOnlyList<AIFunction> AnalysisTools { get; set; } =
        [
            AIFunctionFactory.Create(() => "[]", "get_diagnostics", "Get solution diagnostics"),
            AIFunctionFactory.Create(() => "{}", "search", "Search symbols in workspace"),
        ];

        public Task EnsureConnectedAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<CodeAnalyzerWorkspaceState> GetWorkspaceStateAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new CodeAnalyzerWorkspaceState(
                Status: Status,
                StatusMessage: StatusMessage,
                DefaultSolutionPath: DefaultSolutionPath,
                ActiveWorkspace: new CodeAnalyzerWorkspaceInfo("Surfacekraft", ActiveWorkspacePath ?? "Surfacekraft.slnx", null, 4, [], 4, 0),
                FileWatcherEnabled: FileWatcherEnabled,
                FileWatcherState: FileWatcherState,
                ProviderName: GliderMcpService.ProviderDisplayName));

        public Task<CodeAnalyzerOperationResult> LoadWorkspaceAsync(string path, bool includeProjects = true, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CodeAnalyzerOperationResult(true, null, GetWorkspaceStateAsync(cancellationToken).Result));

        public Task<CodeAnalyzerOperationResult> ReloadWorkspaceAsync(bool includeProjects = true, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CodeAnalyzerOperationResult(true, null, GetWorkspaceStateAsync(cancellationToken).Result));

        public Task<CodeAnalyzerOperationResult> UnloadWorkspaceAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new CodeAnalyzerOperationResult(true, null, GetWorkspaceStateAsync(cancellationToken).Result));

        public SolutionManifestScan ScanSolutionManifest(string path) => new(0, []);
    }

    private sealed class McpPlaygroundFactory : WebApplicationFactory<A2uiPlaygroundAgent>
    {
        private readonly FakeStreamingChatClient _chatClient;
        private readonly FakeMcpClientFactory _mcpClientFactory;
        private readonly FakeGliderService _gliderService;
        private readonly string _configPath;
        private readonly bool _allowStdio;
        private readonly Dictionary<string, string?> _extraConfig;

        public McpPlaygroundFactory(
            FakeStreamingChatClient chatClient,
            FakeMcpClientFactory mcpClientFactory,
            FakeGliderService? gliderService = null,
            string? configPath = null,
            bool allowStdio = true,
            Dictionary<string, string?>? extraConfig = null)
        {
            _chatClient = chatClient;
            _mcpClientFactory = mcpClientFactory;
            _gliderService = gliderService ?? new FakeGliderService();
            _configPath = configPath ?? Path.Combine(Path.GetTempPath(), $"a2ui-mcp-test-{Guid.NewGuid():N}", "playground-mcp.json");
            _allowStdio = allowStdio;
            _extraConfig = extraConfig ?? new Dictionary<string, string?>();
        }

        public string ConfigPath => _configPath;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("OPENAI_ENDPOINT", "https://example.invalid/v1");
            builder.UseSetting("OPENAI_MODEL", "gpt-mcp-test");
            builder.UseSetting("OPENAI_API_KEY", "test-key");
            builder.UseSetting("PLAYGROUND_FRONTEND_URL", "http://127.0.0.1:3199");
            builder.UseSetting("CODE_ANALYZER_ENABLED", "false");
            builder.UseSetting("MCP_APPS_DEMO_ENABLED", "false");
            builder.UseSetting("PLAYGROUND_MCP_CONFIG_PATH", _configPath);
            builder.UseSetting("PLAYGROUND_PROVIDERS_CONFIG_PATH", Path.Combine(Path.GetDirectoryName(_configPath)!, "providers.json"));
            builder.UseSetting("PLAYGROUND_MCP_ALLOW_STDIO", _allowStdio ? "true" : "false");

            foreach (var (key, value) in _extraConfig)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IChatClient>();
                services.AddSingleton<IChatClient>(sp => _chatClient
                    .AsBuilder()
                    .UseFunctionInvocation(configure: fi => fi.MaximumIterationsPerRequest = 12)
                    .Build(sp));

                services.RemoveAll<ICodeAnalyzerMcpService>();
                services.AddSingleton<ICodeAnalyzerMcpService>(_gliderService);

                services.RemoveAll<IMcpClientFactory>();
                services.AddSingleton<IMcpClientFactory>(_mcpClientFactory);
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

    private static StringContent BuildAguiRequest(string prompt, string catalogId = PlaygroundCatalogId, string format = "express")
    {
        var payload = new JsonObject
        {
            ["threadId"] = "thread-mcp-test",
            ["runId"] = $"run-{Guid.NewGuid():N}",
            ["messages"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "msg-1",
                    ["role"] = "user",
                    ["content"] = prompt,
                },
            },
            ["forwardedProps"] = new JsonObject
            {
                ["a2ui"] = new JsonObject
                {
                    ["catalogId"] = catalogId,
                    ["format"] = format,
                },
            },
        };
        return new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
    }

    [Fact]
    public void SecretHelper_DetectsMasksPreservesAndExpandsEnvVars()
    {
        McpSecretHelper.IsSensitiveKey("Authorization").Should().BeTrue();
        McpSecretHelper.IsSensitiveKey("GITHUB_TOKEN").Should().BeTrue();
        McpSecretHelper.IsSensitiveKey("X-Api-Key").Should().BeTrue();
        McpSecretHelper.IsSensitiveKey("NODE_ENV").Should().BeFalse();

        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Authorization"] = "Bearer super-secret",
            ["X-Custom-Header"] = "plain-value",
            ["X-Explicit-Secret"] = "hidden-value",
        };
        var explicitSecrets = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "X-Explicit-Secret" };

        var masked = McpSecretHelper.ToMaskedEntries(values, explicitSecrets);
        masked.Should().Contain(e => e.Key == "Authorization" && e.IsSecret && e.Value == McpSecretHelper.MaskValue);
        masked.Should().Contain(e => e.Key == "X-Explicit-Secret" && e.IsSecret && e.Value == McpSecretHelper.MaskValue);
        masked.Should().Contain(e => e.Key == "X-Custom-Header" && !e.IsSecret && e.Value == "plain-value");

        var (merged, nextSecrets) = McpSecretHelper.MergeKeyValues(
            inputs:
            [
                new McpKeyValueInput { Key = "Authorization", Value = McpSecretHelper.MaskValue, KeepExisting = true },
                new McpKeyValueInput { Key = "X-Custom-Header", Value = "updated-value", IsSecret = false },
            ],
            existingValues: values,
            existingSecretKeys: explicitSecrets,
            StringComparer.OrdinalIgnoreCase);

        merged["Authorization"].Should().Be("Bearer super-secret");
        merged["X-Custom-Header"].Should().Be("updated-value");
        merged.Should().NotContainKey("X-Explicit-Secret");
        nextSecrets.Should().Contain("Authorization");

        var unresolved = new List<string>();
        var expanded = McpSecretHelper.ExpandEnvironmentVariables(
            "Bearer ${KNOWN_TOKEN}-${MISSING_TOKEN}",
            unresolved,
            key => key == "KNOWN_TOKEN" ? "abc123" : null);
        expanded.Should().Be("Bearer abc123-${MISSING_TOKEN}");
        unresolved.Should().Equal(["MISSING_TOKEN"]);

        McpSecretHelper.SlugifyId("My Custom Server!!").Should().Be("my-custom-server");
    }

    [Fact]
    public void JsonImportParser_ParsesMcpServersVsCodeServersAndSkipsReservedGlider()
    {
        const string json = """
        {
          "mcpServers": {
            "glider": {
              "command": "glider"
            },
            "github": {
              "url": "https://api.githubcopilot.com/mcp/",
              "headers": {
                "Authorization": "Bearer ${GITHUB_TOKEN}"
              }
            },
            "filesystem": {
              "command": "npx",
              "args": ["-y", "@modelcontextprotocol/server-filesystem", "."],
              "env": {
                "FS_TOKEN": "top-secret"
              }
            }
          }
        }
        """;

        var parsed = McpJsonImportParser.Parse(json, McpCatalogScope.All);
        parsed.Error.Should().BeNull();
        parsed.Warnings.Should().ContainSingle(w => w.Contains("glider", StringComparison.OrdinalIgnoreCase));
        parsed.Definitions.Should().HaveCount(2);

        var github = parsed.Definitions.Single(d => d.Id == "github");
        github.Transport.Should().Be(McpTransportKind.Http);
        github.Url.Should().Be("https://api.githubcopilot.com/mcp/");
        github.Headers.Should().ContainKey("Authorization");
        github.SecretHeaderKeys.Should().Contain("Authorization");

        var fs = parsed.Definitions.Single(d => d.Id == "filesystem");
        fs.Transport.Should().Be(McpTransportKind.Stdio);
        fs.Command.Should().Be("npx");
        fs.Args.Should().Equal(["-y", "@modelcontextprotocol/server-filesystem", "."]);
        fs.SecretEnvKeys.Should().Contain("FS_TOKEN");

        var vsCode = McpJsonImportParser.Parse("""{ "servers": { "docs": { "type": "sse", "url": "http://localhost:8080/sse" } } }""", McpCatalogScope.Playground);
        vsCode.Error.Should().BeNull();
        vsCode.Definitions.Should().ContainSingle();
        vsCode.Definitions[0].HttpMode.Should().Be(McpHttpMode.Sse);
        vsCode.Definitions[0].CatalogScope.Should().Be(McpCatalogScope.Playground);

        var invalid = McpJsonImportParser.Parse("{ not valid json", McpCatalogScope.All);
        invalid.Error.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task BuiltInGliderAndSeededServers_AreNonDeletableAndPersistLocalOverrides()
    {
        var configPath = Path.Combine(Path.GetTempPath(), $"a2ui-mcp-seed-{Guid.NewGuid():N}", "playground-mcp.json");
        var seededConfig = new Dictionary<string, string?>
        {
            ["Mcp:Servers:0:Id"] = "team-docs",
            ["Mcp:Servers:0:Name"] = "Team Docs",
            ["Mcp:Servers:0:Transport"] = "http",
            ["Mcp:Servers:0:Url"] = "https://docs.internal/mcp",
            ["Mcp:Servers:0:CatalogScope"] = "all",
            ["Mcp:Servers:0:Enabled"] = "true",
        };

        var factory1 = new McpPlaygroundFactory(
            new FakeStreamingChatClient(),
            new FakeMcpClientFactory(),
            configPath: configPath,
            extraConfig: seededConfig);

        using (factory1)
        {
            using var client = factory1.CreateClient();
            var initial = await client.GetFromJsonAsync<JsonObject>("/api/mcp/servers");
            initial.Should().NotBeNull();
            var servers = initial!["servers"]!.AsArray();
            servers.Select(s => s!["id"]!.GetValue<string>()).Should().Contain(["glider", "team-docs"]);

            var glider = servers.Single(s => s!["id"]!.GetValue<string>() == "glider")!.AsObject();
            glider["origin"]!.GetValue<string>().Should().Be("builtIn");
            glider["catalogScope"]!.GetValue<string>().Should().Be("code-analyzer");

            var seeded = servers.Single(s => s!["id"]!.GetValue<string>() == "team-docs")!.AsObject();
            seeded["origin"]!.GetValue<string>().Should().Be("seeded");

            // Built-in & seeded cannot be deleted
            (await client.DeleteAsync("/api/mcp/servers/glider")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await client.DeleteAsync("/api/mcp/servers/team-docs")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

            // Seeded connection settings cannot be edited via PUT
            var putSeeded = await client.PutAsJsonAsync("/api/mcp/servers/team-docs", new
            {
                name = "Hacked",
                transport = "http",
                url = "https://evil.invalid/mcp",
                catalogScope = "all",
            });
            putSeeded.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            // PATCH overrides on Glider & seeded succeed and persist to disk
            var patchGlider = await client.PatchAsJsonAsync("/api/mcp/servers/glider", new
            {
                catalogScope = "all",
                disabledTools = new[] { "search" },
                instructions = "Prefer get_diagnostics first.",
            });
            patchGlider.StatusCode.Should().Be(HttpStatusCode.OK);

            var patchSeeded = await client.PatchAsJsonAsync("/api/mcp/servers/team-docs", new
            {
                enabled = false,
                catalogScope = "playground",
            });
            patchSeeded.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // Restart against the same configPath and confirm local overrides persisted
        using var factory2 = new McpPlaygroundFactory(
            new FakeStreamingChatClient(),
            new FakeMcpClientFactory(),
            configPath: configPath,
            extraConfig: seededConfig);
        using var client2 = factory2.CreateClient();
        var reloaded = await client2.GetFromJsonAsync<JsonObject>("/api/mcp/servers");
        var reloadedServers = reloaded!["servers"]!.AsArray();

        var glider2 = reloadedServers.Single(s => s!["id"]!.GetValue<string>() == "glider")!.AsObject();
        glider2["catalogScope"]!.GetValue<string>().Should().Be("all");
        glider2["instructions"]!.GetValue<string>().Should().Be("Prefer get_diagnostics first.");
        glider2["tools"]!.AsArray()
            .Single(t => t!["name"]!.GetValue<string>() == "search")!["enabled"]!.GetValue<bool>()
            .Should().BeFalse();

        var seeded2 = reloadedServers.Single(s => s!["id"]!.GetValue<string>() == "team-docs")!.AsObject();
        seeded2["enabled"]!.GetValue<bool>().Should().BeFalse();
        seeded2["catalogScope"]!.GetValue<string>().Should().Be("playground");
    }

    [Fact]
    public async Task UserServerCrud_MasksAndPreservesSecrets_EnforcesStdioKillSwitch_AndImportsJson()
    {
        var mcpFactory = new FakeMcpClientFactory();
        var disposed = false;
        var extraToolEnabled = false;
        mcpFactory.Handler = (def, _, _, warnings, _) =>
        {
            var tools = new List<McpDiscoveredTool>
            {
                new(AIFunctionFactory.Create(() => "ok", "alpha"), "alpha", null, "Alpha tool", true, false, true, false),
            };
            if (extraToolEnabled)
            {
                tools.Add(new(AIFunctionFactory.Create(() => "ok", "beta"), "beta", null, "Newly added tool", true, false, true, false));
            }
            return Task.FromResult<IMcpClientHandle>(new FakeMcpClientHandle(tools, () => disposed = true, warnings));
        };

        using var factory = new McpPlaygroundFactory(new FakeStreamingChatClient(), mcpFactory, allowStdio: false);
        using var client = factory.CreateClient();

        // Stdio blocked when PLAYGROUND_MCP_ALLOW_STDIO=false
        var blockedStdio = await client.PostAsJsonAsync("/api/mcp/servers", new
        {
            name = "Local FS",
            transport = "stdio",
            command = "npx",
            args = new[] { "-y", "server-fs" },
            catalogScope = "all",
        });
        blockedStdio.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Create HTTP server with secret header
        var createRes = await client.PostAsJsonAsync("/api/mcp/servers", new
        {
            name = "My Remote MCP",
            transport = "http",
            httpMode = "streamableHttp",
            url = "https://remote.example/mcp",
            catalogScope = "playground",
            enabled = true,
            headers = new object[]
            {
                new { key = "Authorization", value = "Bearer secret-123", isSecret = true },
                new { key = "X-Tenant", value = "acme", isSecret = false },
            },
            instructions = "Use alpha for lookups.",
        });
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var createBody = await createRes.Content.ReadFromJsonAsync<JsonObject>();
        var serverId = createBody!["server"]!["id"]!.GetValue<string>();
        serverId.Should().Be("my-remote-mcp");

        // Secret header is masked in API response, while factory received real value
        var headers = createBody["server"]!["headers"]!.AsArray();
        headers.Single(h => h!["key"]!.GetValue<string>() == "Authorization")!["value"]!.GetValue<string>()
            .Should().Be(McpSecretHelper.MaskValue);
        headers.Single(h => h!["key"]!.GetValue<string>() == "X-Tenant")!["value"]!.GetValue<string>()
            .Should().Be("acme");
        mcpFactory.ConnectCalls.Last().Headers["Authorization"].Should().Be("Bearer secret-123");

        // Test connection against existing server preserves masked secret and reports unresolved ${VAR} warnings
        var testRes = await client.PostAsJsonAsync($"/api/mcp/servers/{serverId}/test", new
        {
            name = "My Remote MCP",
            transport = "http",
            url = "https://remote.example/mcp",
            catalogScope = "playground",
            headers = new object[]
            {
                new { key = "Authorization", value = McpSecretHelper.MaskValue, keepExisting = true },
                new { key = "X-Missing", value = "${UNSET_TEST_VAR_XYZ}", isSecret = false },
            },
        });
        testRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var testBody = await testRes.Content.ReadFromJsonAsync<JsonObject>();
        testBody!["ok"]!.GetValue<bool>().Should().BeTrue();
        testBody["warnings"]!.AsArray().Select(w => w!.GetValue<string>())
            .Should().Contain(w => w.Contains("UNSET_TEST_VAR_XYZ", StringComparison.Ordinal));
        mcpFactory.ConnectCalls.Last().Headers["Authorization"].Should().Be("Bearer secret-123");

        // PUT partial edit keeps existing secret
        var putRes = await client.PutAsJsonAsync($"/api/mcp/servers/{serverId}", new
        {
            name = "My Remote MCP v2",
            transport = "http",
            httpMode = "auto",
            url = "https://remote.example/mcp/v2",
            catalogScope = "all",
            enabled = true,
            headers = new object[]
            {
                new { key = "Authorization", value = McpSecretHelper.MaskValue, keepExisting = true },
            },
        });
        putRes.StatusCode.Should().Be(HttpStatusCode.OK);
        mcpFactory.ConnectCalls.Last().Headers["Authorization"].Should().Be("Bearer secret-123");

        // Disable 'alpha', then reconnect when server exposes a new tool 'beta' -> 'beta' defaults to enabled!
        await client.PatchAsJsonAsync($"/api/mcp/servers/{serverId}", new { disabledTools = new[] { "alpha" } });
        extraToolEnabled = true;
        var reconnectRes = await client.PostAsync($"/api/mcp/servers/{serverId}/reconnect", content: null);
        reconnectRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var reconnectBody = await reconnectRes.Content.ReadFromJsonAsync<JsonObject>();
        var reconnectTools = reconnectBody!["server"]!["tools"]!.AsArray();
        reconnectTools.Single(t => t!["name"]!.GetValue<string>() == "alpha")!["enabled"]!.GetValue<bool>().Should().BeFalse();
        reconnectTools.Single(t => t!["name"]!.GetValue<string>() == "beta")!["enabled"]!.GetValue<bool>().Should().BeTrue();

        // Import JSON preview + commit (skip vs overwrite)
        const string importJson = """
        {
          "mcpServers": {
            "my-remote-mcp": { "url": "https://overwrite.example/mcp" },
            "second-http": { "url": "https://second.example/mcp" }
          }
        }
        """;
        var previewRes = await client.PostAsJsonAsync("/api/mcp/servers/import", new
        {
            json = importJson,
            conflictMode = "preview",
            defaultCatalogScope = "all",
        });
        previewRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var previewBody = await previewRes.Content.ReadFromJsonAsync<JsonObject>();
        previewBody!["previewOnly"]!.GetValue<bool>().Should().BeTrue();
        previewBody["items"]!.AsArray().Should().HaveCount(2);

        var skipRes = await client.PostAsJsonAsync("/api/mcp/servers/import", new
        {
            json = importJson,
            conflictMode = "skip",
            defaultCatalogScope = "all",
        });
        var skipBody = await skipRes.Content.ReadFromJsonAsync<JsonObject>();
        skipBody!["importedCount"]!.GetValue<int>().Should().Be(1);
        skipBody["skippedCount"]!.GetValue<int>().Should().Be(1);

        var overwriteRes = await client.PostAsJsonAsync("/api/mcp/servers/import", new
        {
            json = importJson,
            conflictMode = "overwrite",
            defaultCatalogScope = "all",
        });
        var overwriteBody = await overwriteRes.Content.ReadFromJsonAsync<JsonObject>();
        overwriteBody!["overwrittenCount"]!.GetValue<int>().Should().Be(2);

        // Delete server disposes client handle
        var delRes = await client.DeleteAsync($"/api/mcp/servers/{serverId}");
        delRes.StatusCode.Should().Be(HttpStatusCode.OK);
        disposed.Should().BeTrue();
    }

    [Fact]
    public async Task ToolCollisionDisambiguation_PrefixesCollidingToolsOnly_AndSkipsFailingServersGracefully()
    {
        var mcpFactory = new FakeMcpClientFactory();
        mcpFactory.Handler = (def, _, _, warnings, _) =>
        {
            if (def.Id == "broken-server")
            {
                throw new InvalidOperationException("Connection refused by upstream host.");
            }

            if (def.Id == "server-a")
            {
                return Task.FromResult<IMcpClientHandle>(new FakeMcpClientHandle(
                [
                    new(AIFunctionFactory.Create(() => "A", "search"), "search", null, "Search A", true, false, true, false),
                    new(AIFunctionFactory.Create(() => "UA", "unique_a"), "unique_a", null, "Unique A", true, false, true, false),
                ],
                warnings: warnings));
            }

            return Task.FromResult<IMcpClientHandle>(new FakeMcpClientHandle(
            [
                new(AIFunctionFactory.Create(() => "B", "search"), "search", null, "Search B", true, false, true, false),
                new(AIFunctionFactory.Create(() => "UB", "unique_b"), "unique_b", null, "Unique B", true, false, true, false),
            ],
            warnings: warnings));
        };

        using var factory = new McpPlaygroundFactory(new FakeStreamingChatClient(), mcpFactory);
        using var client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/mcp/servers", new { id = "server-a", name = "Server A", transport = "http", url = "https://a.example/mcp", catalogScope = "playground", enabled = true });
        await client.PostAsJsonAsync("/api/mcp/servers", new { id = "server-b", name = "Server B", transport = "http", url = "https://b.example/mcp", catalogScope = "playground", enabled = true });
        await client.PostAsJsonAsync("/api/mcp/servers", new { id = "broken-server", name = "Broken", transport = "http", url = "https://broken.example/mcp", catalogScope = "playground", enabled = true });

        var registry = factory.Services.GetRequiredService<IMcpServerRegistry>();
        var snapshot = registry.GetSnapshot();
        var broken = snapshot.Servers.Single(s => s.Id == "broken-server");
        broken.Status.Should().Be(McpServerConnectionStatus.Error);
        broken.StatusMessage.Should().Contain("Connection refused");

        var toolset = registry.GetActiveToolset(PlaygroundCatalogId);
        toolset.Tools.Select(t => t.Name).Should().BeEquivalentTo(["server-a__search", "unique_a", "server-b__search", "unique_b"]);
        toolset.AttributionByExposedName["server-a__search"].ServerId.Should().Be("server-a");
        toolset.AttributionByExposedName["server-b__search"].ServerId.Should().Be("server-b");
        toolset.AttributionByExposedName["unique_a"].RawToolName.Should().Be("unique_a");

        // In code-analyzer catalog, playground-scoped servers are excluded while Glider (default scope) is active
        var caToolset = registry.GetActiveToolset(CodeAnalyzerCatalogId);
        caToolset.Tools.Select(t => t.Name).Should().BeEquivalentTo(["get_diagnostics", "search"]);
    }

    [Fact]
    public async Task EndToEndAgUiRun_InPlaygroundCatalog_ExecutesCustomMcpTool_StreamsProgress_AndEmitsSpans()
    {
        var toolInvoked = 0;
        var mcpFactory = new FakeMcpClientFactory();
        mcpFactory.Handler = (def, _, _, warnings, _) =>
        {
            var innerFn = AIFunctionFactory.Create(
                (string sku) =>
                {
                    Interlocked.Increment(ref toolInvoked);
                    return $"{{\"sku\":\"{sku}\",\"inStock\":42}}";
                },
                "lookup_inventory",
                "Returns current stock levels for a SKU");
            var traced = new TracedCustomMcpTool(
                innerFn,
                def.Id,
                def.Name,
                "lookup_inventory",
                "lookup_inventory",
                TimeSpan.FromSeconds(15));
            return Task.FromResult<IMcpClientHandle>(new FakeMcpClientHandle(
            [
                new(
                    Function: traced,
                    Name: "lookup_inventory",
                    Title: "Lookup Inventory",
                    Description: "Returns current stock levels for a SKU",
                    ReadOnlyHint: true,
                    DestructiveHint: false,
                    IdempotentHint: true,
                    OpenWorldHint: false),
            ],
            warnings: warnings));
        };

        var chatClient = new FakeStreamingChatClient();
        // Turn 1: model requests tool call lookup_inventory("SKU-99")
        chatClient.EnqueueHandler((_, _, _) => StreamToolCall("call-inv-1", "lookup_inventory", new Dictionary<string, object?> { ["sku"] = "SKU-99" }));
        // Turn 2: model returns an A2UI Express surface with the tool result
        chatClient.EnqueueTextReply(
            """
            <a2ui>
            root = Column(children=[card])
            card = Card(child=txt)
            txt = Text(text="SKU-99 has 42 units in stock")
            </a2ui>
            """);

        var capturedMcpActivities = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == GliderMcpService.McpActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => capturedMcpActivities.Add(activity),
        };
        ActivitySource.AddActivityListener(listener);

        using var factory = new McpPlaygroundFactory(chatClient, mcpFactory);
        using var client = factory.CreateClient();

        var addRes = await client.PostAsJsonAsync("/api/mcp/servers", new
        {
            id = "warehouse",
            name = "Warehouse MCP",
            transport = "http",
            url = "https://warehouse.example/mcp",
            catalogScope = "playground",
            enabled = true,
            instructions = "Always report SKU counts cleanly in a Card.",
        });
        addRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var runRes = await client.PostAsync(
            "/api/agui/agent/default/run",
            BuildAguiRequest("How many units of SKU-99 are in stock?", PlaygroundCatalogId));
        var events = await ParseSseEventsAsync(runRes);

        toolInvoked.Should().Be(1);

        // 1. System prompt injected CONNECTED MCP SERVERS & TOOLS + custom per-server instructions
        var systemPrompt = chatClient.RecordedCalls[0]
            .First(m => m.Role == ChatRole.System)
            .Text;
        systemPrompt.Should().Contain("CONNECTED MCP SERVERS & TOOLS");
        systemPrompt.Should().Contain("Warehouse MCP");
        systemPrompt.Should().Contain("lookup_inventory");
        systemPrompt.Should().Contain("Always report SKU counts cleanly in a Card.");

        // 2. Pipeline emitted data:start and data:done with serverId/serverName
        var pipelineEvents = events
            .Where(e => e["type"]?.GetValue<string>() == "CUSTOM" && e["name"]?.GetValue<string>() == "a2ui.pipeline")
            .Select(e => e["value"]!.AsObject())
            .ToList();

        var dataStart = pipelineEvents.FirstOrDefault(v => v["stage"]?.GetValue<string>() == "data:start");
        dataStart.Should().NotBeNull();
        dataStart!["tool"]!.GetValue<string>().Should().Be("lookup_inventory");
        dataStart["serverId"]!.GetValue<string>().Should().Be("warehouse");
        dataStart["serverName"]!.GetValue<string>().Should().Be("Warehouse MCP");

        var dataDone = pipelineEvents.FirstOrDefault(v => v["stage"]?.GetValue<string>() == "data:done");
        dataDone.Should().NotBeNull();
        dataDone!["ok"]!.GetValue<bool>().Should().BeTrue();
        dataDone["serverId"]!.GetValue<string>().Should().Be("warehouse");

        // 3. Live OperationProgress activity surface was streamed even in UI Playground catalog
        events.Any(e =>
            e["type"]?.GetValue<string>() == "ACTIVITY_SNAPSHOT" &&
            e.ToJsonString().Contains("Querying MCP tools", StringComparison.Ordinal) &&
            e.ToJsonString().Contains("Warehouse MCP", StringComparison.Ordinal))
            .Should().BeTrue();

        // 4. OTel MCP span recorded with server and tool tags
        capturedMcpActivities.Should().Contain(a =>
            a.OperationName == "mcp.tool.lookup_inventory" &&
            Equals(a.GetTagItem("mcp.server.id"), "warehouse") &&
            Equals(a.GetTagItem("mcp.tool.name"), "lookup_inventory"));

        // 5. Disabling lookup_inventory removes it from ChatOptions.Tools on the next run
        await client.PatchAsJsonAsync("/api/mcp/servers/warehouse", new { disabledTools = new[] { "lookup_inventory" } });
        chatClient.EnqueueTextReply(
            """
            <a2ui>
            root = Column(children=[txt])
            txt = Text(text="No inventory tool available.")
            </a2ui>
            """);
        var runRes2 = await client.PostAsync(
            "/api/agui/agent/default/run",
            BuildAguiRequest("Check SKU-99 again", PlaygroundCatalogId));
        (await ParseSseEventsAsync(runRes2)).Should().NotBeEmpty();

        var secondRunOptions = chatClient.RecordedOptions.Last();
        (secondRunOptions?.Tools ?? []).Should().NotContain(t => t.Name == "lookup_inventory");
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> StreamToolCall(
        string callId,
        string toolName,
        IDictionary<string, object?> args,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        yield return new ChatResponseUpdate(
            ChatRole.Assistant,
            [new FunctionCallContent(callId, toolName, args)]);
        await Task.Yield();
    }
}
