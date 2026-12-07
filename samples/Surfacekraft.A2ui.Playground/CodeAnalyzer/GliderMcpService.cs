using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Surfacekraft.A2ui.Playground.Configuration;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Surfacekraft.A2ui.Playground.CodeAnalyzer;

/// <summary>
/// Glider MCP implementation of <see cref="ICodeAnalyzerMcpService"/> communicating with
/// <c>dotnet tool exec "glider@*"</c> over stdio, exposing strictly read-only analysis
/// tools plus dry-run diff-preview wrappers (<c>organize_usings</c> / <c>format_document</c>
/// locked to <c>applyChanges=false</c>, <c>includeDiff=true</c>), recording
/// <see cref="McpActivitySourceName"/> telemetry spans, and managing the single active workspace.
/// </summary>
public sealed partial class GliderMcpService : ICodeAnalyzerMcpService, IHostedService, IAsyncDisposable
{
    public const string McpActivitySourceName = "Surfacekraft.A2ui.Playground.Mcp";
    public const string ProviderDisplayName = "Glider Roslyn MCP";

    public static readonly ActivitySource ActivitySource = new(McpActivitySourceName);

    /// <summary>
    /// Strictly read-only Glider tools exposed directly to the chat model via <see cref="AnalysisTools"/>.
    /// Excludes all source-editing, refactoring, package-mutation, feedback, lifecycle, and <c>batch</c> tools.
    /// </summary>
    public static readonly IReadOnlySet<string> ReadOnlyLlmToolAllowlist = new HashSet<string>(StringComparer.Ordinal)
    {
        // Discovery & Source
        "find_code",
        "semantic_query",
        "search_text",
        "get_structure",
        "get_symbol_at_position",
        "get_symbol_info",
        "get_type_info",
        "get_source",
        "get_file_contents",
        "view_external_definition",

        // Relationships & Hierarchy
        "find_references",
        "find_callers",
        "get_outgoing_calls",
        "find_implementations",
        "find_overrides",
        "get_type_hierarchy",
        "get_type_dependencies",

        // Architecture, Packages & Workspace Status
        "get_project_graph",
        "get_project_format_summary",
        "server_status",
        "find_package_usages",
        "find_package_consolidation_candidates",
        "find_unused_project_references",
        "find_external_dependency_usages",

        // Health, Complexity, Diagnostics & Git Change Impact
        "analyze_complexity",
        "get_diagnostics",
        "diagnostic_hotspots",
        "find_unused_symbols",
        "find_unused_parameters",
        "changed_symbols",
        "analyze_change_impact",
    };

    /// <summary>
    /// Glider tools exposed to the chat model ONLY through <see cref="ReadOnlyDiffPreviewMcpTool"/>
    /// so <c>applyChanges</c> is unconditionally forced to <c>false</c> and <c>includeDiff</c> to <c>true</c>.
    /// </summary>
    public static readonly IReadOnlySet<string> DryRunPreviewToolNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "organize_usings",
        "format_document",
    };

    private readonly PlaygroundOptions _options;
    private readonly IHostEnvironment _environment;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<GliderMcpService> _logger;
    private readonly SemaphoreSlim _connectLock = new(1, 1);
    private readonly Lock _shutdownLock = new();

    private McpClient? _client;
    private Task? _backgroundConnectTask;
    private CancellationTokenSource? _hostCts;
    private Task? _shutdownTask;
    private IReadOnlyList<AIFunction> _analysisTools = [];
    private volatile CodeAnalyzerConnectionStatus _status = CodeAnalyzerConnectionStatus.Starting;
    private volatile string? _statusMessage;
    private volatile string? _activeWorkspacePath;
    private string? _defaultSolutionPath;
    private string? _repoRoot;
    private int _stopping;
    private int _disposed;

    public GliderMcpService(
        PlaygroundOptions options,
        IHostEnvironment environment,
        ILoggerFactory loggerFactory)
    {
        _options = options;
        _environment = environment;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<GliderMcpService>();

        _repoRoot = ResolveRepoRoot(_environment.ContentRootPath);
        _defaultSolutionPath = ResolveDefaultSolutionPath(_options.CodeAnalyzer.SolutionPath, _repoRoot);
        _activeWorkspacePath = _defaultSolutionPath;

        if (!_options.CodeAnalyzer.Enabled)
        {
            _status = CodeAnalyzerConnectionStatus.Disabled;
            _statusMessage = "Code Analyzer MCP integration is disabled (CODE_ANALYZER_ENABLED=false).";
        }
    }

    public CodeAnalyzerConnectionStatus Status => _status;
    public string? StatusMessage => _statusMessage;
    public string? ActiveWorkspacePath => _activeWorkspacePath;
    public IReadOnlyList<AIFunction> AnalysisTools => _analysisTools;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        lock (_shutdownLock)
        {
            if (!_options.CodeAnalyzer.Enabled ||
                Volatile.Read(ref _stopping) != 0 ||
                Volatile.Read(ref _disposed) != 0 ||
                _shutdownTask is not null)
            {
                return Task.CompletedTask;
            }

            var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _hostCts = cts;
            // Connect in the background so host HTTP startup is immediate while Glider warms the workspace.
            var connectTask = Task.Run(() => EnsureConnectedCoreAsync(cts.Token), CancellationToken.None);
            Volatile.Write(ref _backgroundConnectTask, connectTask);
            return Task.CompletedTask;
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Interlocked.Exchange(ref _stopping, 1);
        await ShutdownAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task EnsureConnectedAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.CodeAnalyzer.Enabled)
        {
            return;
        }

        if (_client is not null && _status == CodeAnalyzerConnectionStatus.Ready)
        {
            return;
        }

        if (_backgroundConnectTask is { IsCompleted: false } bg)
        {
            try
            {
                await bg.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Retried cleanly below.
            }
        }

        if (_client is null || _status != CodeAnalyzerConnectionStatus.Ready)
        {
            await EnsureConnectedCoreAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<CodeAnalyzerWorkspaceState> GetWorkspaceStateAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.CodeAnalyzer.Enabled)
        {
            return BuildEmptyState();
        }

        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        if (_client is null)
        {
            return BuildEmptyState();
        }

        return await FetchStateFromMcpAsync(_client, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CodeAnalyzerOperationResult> LoadWorkspaceAsync(
        string path,
        bool includeProjects = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var fullPath = Path.GetFullPath(path.Trim());
        if (!File.Exists(fullPath))
        {
            var errState = await GetWorkspaceStateAsync(cancellationToken).ConfigureAwait(false);
            return new CodeAnalyzerOperationResult(false, $"Workspace file not found: {fullPath}", errState);
        }

        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        if (_client is null)
        {
            return new CodeAnalyzerOperationResult(false, _statusMessage ?? "Glider MCP server is unavailable.", BuildEmptyState());
        }

        var args = new Dictionary<string, object?>
        {
            ["filePath"] = fullPath,
            ["includeProjects"] = includeProjects,
        };
        if (_options.CodeAnalyzer.NoWatch)
        {
            args["noWatch"] = true;
        }

        using var activity = ActivitySource.StartActivity("mcp.tool.load");
        activity?.SetTag("mcp.workspace.path", fullPath);

        try
        {
            var result = await _client.CallToolAsync("load", args, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            var json = ExtractJsonObject(result);
            var ok = result.IsError != true && (ReadBool(json, "success") ?? true);
            if (!ok)
            {
                var errMsg = ExtractErrorMessage(result, json) ?? "Failed to load workspace.";
                activity?.SetStatus(ActivityStatusCode.Error, errMsg);
                var errState = await FetchStateFromMcpAsync(_client, cancellationToken).ConfigureAwait(false);
                return new CodeAnalyzerOperationResult(false, errMsg, errState);
            }

            _activeWorkspacePath = ReadString(json, "loadedPath") ?? fullPath;
            var state = await FetchStateFromMcpAsync(_client, cancellationToken).ConfigureAwait(false);
            return new CodeAnalyzerOperationResult(true, null, state);
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            _logger.LogWarning(ex, "Glider load failed for {Path}", fullPath);
            return new CodeAnalyzerOperationResult(false, ex.Message, BuildEmptyState());
        }
    }

    public async Task<CodeAnalyzerOperationResult> ReloadWorkspaceAsync(
        bool includeProjects = true,
        CancellationToken cancellationToken = default)
    {
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        if (_client is null)
        {
            return new CodeAnalyzerOperationResult(false, _statusMessage ?? "Glider MCP server is unavailable.", BuildEmptyState());
        }

        using var activity = ActivitySource.StartActivity("mcp.tool.reload");
        try
        {
            var result = await _client.CallToolAsync(
                    "reload",
                    new Dictionary<string, object?> { ["includeProjects"] = includeProjects },
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            var json = ExtractJsonObject(result);
            var ok = result.IsError != true && (ReadBool(json, "success") ?? true);
            var err = ok ? null : ExtractErrorMessage(result, json) ?? "Failed to reload workspace.";
            if (!ok)
            {
                activity?.SetStatus(ActivityStatusCode.Error, err);
            }

            var state = await FetchStateFromMcpAsync(_client, cancellationToken).ConfigureAwait(false);
            return new CodeAnalyzerOperationResult(ok, err, state);
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            _logger.LogWarning(ex, "Glider reload failed.");
            return new CodeAnalyzerOperationResult(false, ex.Message, BuildEmptyState());
        }
    }

    public async Task<CodeAnalyzerOperationResult> UnloadWorkspaceAsync(
        CancellationToken cancellationToken = default)
    {
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        if (_client is null)
        {
            return new CodeAnalyzerOperationResult(false, _statusMessage ?? "Glider MCP server is unavailable.", BuildEmptyState());
        }

        using var activity = ActivitySource.StartActivity("mcp.tool.unload");
        try
        {
            var result = await _client.CallToolAsync("unload", new Dictionary<string, object?>(), cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            var json = ExtractJsonObject(result);
            var ok = result.IsError != true && (ReadBool(json, "success") ?? true);
            var err = ok ? null : ExtractErrorMessage(result, json) ?? "Failed to unload workspace.";
            if (ok)
            {
                _activeWorkspacePath = null;
            }
            else
            {
                activity?.SetStatus(ActivityStatusCode.Error, err);
            }

            var state = await FetchStateFromMcpAsync(_client, cancellationToken).ConfigureAwait(false);
            return new CodeAnalyzerOperationResult(ok, err, state);
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            _logger.LogWarning(ex, "Glider unload failed.");
            return new CodeAnalyzerOperationResult(false, ex.Message, BuildEmptyState());
        }
    }

    public SolutionManifestScan ScanSolutionManifest(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return new SolutionManifestScan(0, []);
        }

        try
        {
            var ext = Path.GetExtension(path);
            if (string.Equals(ext, ".csproj", StringComparison.OrdinalIgnoreCase))
            {
                return new SolutionManifestScan(1, [Path.GetFileNameWithoutExtension(path)]);
            }

            if (string.Equals(ext, ".slnx", StringComparison.OrdinalIgnoreCase))
            {
                var doc = XDocument.Load(path);
                var names = doc
                    .Descendants("Project")
                    .Select(e => e.Attribute("Path")?.Value)
                    .Where(p => !string.IsNullOrWhiteSpace(p))
                    .Select(p => Path.GetFileNameWithoutExtension(p!.Replace('\\', '/')))
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                return new SolutionManifestScan(names.Count, names);
            }

            if (string.Equals(ext, ".sln", StringComparison.OrdinalIgnoreCase))
            {
                var names = new List<string>();
                foreach (var line in File.ReadLines(path))
                {
                    var match = SlnProjectLineRegex().Match(line);
                    if (!match.Success)
                    {
                        continue;
                    }

                    var typeGuid = match.Groups[1].Value;
                    if (string.Equals(typeGuid, "2150E333-8FDC-42A3-9474-1A3956D46DE8", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var name = match.Groups[2].Value.Trim();
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        names.Add(name);
                    }
                }

                return new SolutionManifestScan(names.Count, names);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Lightweight manifest pre-scan failed for {Path}", path);
        }

        return new SolutionManifestScan(0, []);
    }

    private async Task EnsureConnectedCoreAsync(CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _stopping) != 0 ||
            Volatile.Read(ref _disposed) != 0 ||
            !_options.CodeAnalyzer.Enabled)
        {
            return;
        }

        await _connectLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Volatile.Read(ref _stopping) != 0 ||
                Volatile.Read(ref _disposed) != 0 ||
                (_client is not null && _status == CodeAnalyzerConnectionStatus.Ready))
            {
                return;
            }

            await DisposeClientInternalAsync().ConfigureAwait(false);

            _status = CodeAnalyzerConnectionStatus.Starting;
            _statusMessage = "Connecting to Glider Roslyn MCP...";

            var (command, arguments, workDir) = BuildCommandSpec();
            var transportOptions = new StdioClientTransportOptions
            {
                Name = "glider-mcp",
                Command = command,
                Arguments = arguments,
                WorkingDirectory = workDir,
                StandardErrorLines = line =>
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        _logger.LogDebug("[glider] {Line}", line);
                    }
                },
            };

            var transport = new StdioClientTransport(transportOptions, _loggerFactory);
            var client = await McpClient.CreateAsync(transport, loggerFactory: _loggerFactory, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            var tools = await client.ListToolsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            var exposedTools = BuildSafeLlmToolList(tools);

            _client = client;
            _analysisTools = exposedTools;
            _status = CodeAnalyzerConnectionStatus.Ready;
            _statusMessage = $"Connected ({exposedTools.Count} read-only tools)";

            await FetchStateFromMcpAsync(client, cancellationToken).ConfigureAwait(false);

            _logger.LogInformation(
                "Glider MCP connected: command={Command}, analysisTools={ToolCount}, defaultSolution={Solution}",
                command,
                exposedTools.Count,
                _defaultSolutionPath ?? "(none)");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _status = CodeAnalyzerConnectionStatus.Unavailable;
            _statusMessage = ex.Message;
            _analysisTools = [];
            _logger.LogWarning(ex, "Glider MCP could not be started cleanly; continuing without live Code Analyzer tools.");
        }
        finally
        {
            _connectLock.Release();
        }
    }

    internal static IReadOnlyList<AIFunction> BuildSafeLlmToolList(IEnumerable<McpClientTool> serverTools)
    {
        var result = new List<AIFunction>();
        foreach (var tool in serverTools.OrderBy(t => t.Name, StringComparer.Ordinal))
        {
            if (ReadOnlyLlmToolAllowlist.Contains(tool.Name))
            {
                result.Add(new TracedMcpTool(tool));
            }
            else if (DryRunPreviewToolNames.Contains(tool.Name))
            {
                result.Add(new ReadOnlyDiffPreviewMcpTool(tool));
            }
        }

        return result;
    }

    private (string Command, List<string> Arguments, string WorkingDirectory) BuildCommandSpec()
    {
        var workDir = _repoRoot ?? _environment.ContentRootPath;
        var configured = _options.CodeAnalyzer.McpCommand;
        if (!string.IsNullOrWhiteSpace(configured))
        {
            var args = new List<string> { "--no-telemetry" };
            if (_options.CodeAnalyzer.NoWatch)
            {
                args.Add("--no-watch");
            }

            if (!string.IsNullOrWhiteSpace(_defaultSolutionPath))
            {
                args.Add("--solution");
                args.Add(_defaultSolutionPath);
            }

            return (configured.Trim(), args, workDir);
        }

        var dotnetArgs = new List<string>
        {
            "tool",
            "exec",
            "glider@*",
            "--verbosity",
            "quiet",
            "--",
            "--no-telemetry",
        };
        if (_options.CodeAnalyzer.NoWatch)
        {
            dotnetArgs.Add("--no-watch");
        }

        if (!string.IsNullOrWhiteSpace(_defaultSolutionPath))
        {
            dotnetArgs.Add("--solution");
            dotnetArgs.Add(_defaultSolutionPath);
        }

        return ("dotnet", dotnetArgs, workDir);
    }

    private async Task<CodeAnalyzerWorkspaceState> FetchStateFromMcpAsync(
        McpClient client,
        CancellationToken cancellationToken)
    {
        try
        {
            var statusResult = await client.CallToolAsync(
                    "server_status",
                    new Dictionary<string, object?>
                    {
                        ["includeProjects"] = true,
                        ["includeProjectFormatSummary"] = true,
                    },
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            var statusJson = ExtractJsonObject(statusResult);
            if (statusJson is null)
            {
                return BuildEmptyState();
            }

            var solutionLoaded = ReadBool(statusJson, "solutionLoaded") ?? false;
            var solutionPath = ReadString(statusJson, "solutionPath");
            var solutionRoot = ReadString(statusJson, "solutionRoot");

            var watcherObj = statusJson["fileWatcher"] as JsonObject;
            var watcherEnabled = ReadBool(watcherObj, "enabled") ?? false;
            var watcherState = ReadString(watcherObj, "state") ?? (watcherEnabled ? "watching" : "stopped");

            CodeAnalyzerWorkspaceInfo? workspace = null;
            if (solutionLoaded && !string.IsNullOrWhiteSpace(solutionPath))
            {
                _activeWorkspacePath = solutionPath;
                var projects = ExtractProjectNames(statusJson);
                var projectCount = ReadInt(statusJson, "projectCount")
                    ?? (projects.Count > 0 ? projects.Count : ScanSolutionManifest(solutionPath).ProjectCount);

                var fmt = statusJson["projectFormatSummary"]?["formatCounts"] as JsonObject;
                var sdkStyleCount = ReadInt(fmt, "sdkStyle") ?? 0;
                var legacyCount = ReadInt(fmt, "legacy") ?? 0;

                workspace = new CodeAnalyzerWorkspaceInfo(
                    Name: Path.GetFileNameWithoutExtension(solutionPath),
                    Path: solutionPath,
                    SolutionRoot: solutionRoot,
                    ProjectCount: projectCount,
                    Projects: projects,
                    SdkStyleCount: sdkStyleCount,
                    LegacyCount: legacyCount);
            }
            else
            {
                _activeWorkspacePath = null;
            }

            return new CodeAnalyzerWorkspaceState(
                Status: _status,
                StatusMessage: _statusMessage,
                DefaultSolutionPath: _defaultSolutionPath,
                ActiveWorkspace: workspace,
                FileWatcherEnabled: watcherEnabled,
                FileWatcherState: watcherState,
                ProviderName: ProviderDisplayName);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to query Glider server_status; marking connection unavailable.");
            _status = CodeAnalyzerConnectionStatus.Unavailable;
            _statusMessage = ex.Message;
            return BuildEmptyState();
        }
    }

    private CodeAnalyzerWorkspaceState BuildEmptyState() => new(
        Status: _status,
        StatusMessage: _statusMessage,
        DefaultSolutionPath: _defaultSolutionPath,
        ActiveWorkspace: null,
        FileWatcherEnabled: false,
        FileWatcherState: "stopped",
        ProviderName: ProviderDisplayName);

    private static List<string> ExtractProjectNames(JsonObject statusJson)
    {
        var names = new List<string>();
        var items = statusJson["projects"]?["items"] as JsonArray ?? statusJson["projects"] as JsonArray;
        if (items is null)
        {
            return names;
        }

        foreach (var item in items)
        {
            if (item is JsonValue jv && jv.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s))
            {
                names.Add(s);
            }
            else if (item is JsonObject po)
            {
                var name = ReadString(po, "name") ?? ReadString(po, "assemblyName");
                if (!string.IsNullOrWhiteSpace(name))
                {
                    names.Add(name);
                }
            }
        }

        return names;
    }

    private static JsonObject? ExtractJsonObject(CallToolResult result)
    {
        if (result.StructuredContent is { ValueKind: JsonValueKind.Object } structured)
        {
            return JsonNode.Parse(structured.GetRawText()) as JsonObject;
        }

        if (result.Content is { Count: > 0 })
        {
            foreach (var block in result.Content)
            {
                if (block is TextContentBlock textBlock && !string.IsNullOrWhiteSpace(textBlock.Text))
                {
                    try
                    {
                        if (JsonNode.Parse(textBlock.Text) is JsonObject parsed)
                        {
                            return parsed;
                        }
                    }
                    catch (JsonException)
                    {
                        // Non-JSON text payload handled separately.
                    }
                }
            }
        }

        return null;
    }

    private static string? ExtractErrorMessage(CallToolResult result, JsonObject? json)
    {
        var fromJson = ReadString(json, "error")
            ?? ReadString(json, "message")
            ?? ReadString(json, "detail")
            ?? (json?["error"] is JsonObject errObj ? ReadString(errObj, "message") : null);
        if (!string.IsNullOrWhiteSpace(fromJson))
        {
            return fromJson;
        }

        if (result.Content is { Count: > 0 })
        {
            foreach (var block in result.Content)
            {
                if (block is TextContentBlock textBlock && !string.IsNullOrWhiteSpace(textBlock.Text))
                {
                    return textBlock.Text.Trim();
                }
            }
        }

        return null;
    }

    private static string? ReadString(JsonObject? obj, string key) =>
        obj?[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static int? ReadInt(JsonObject? obj, string key) =>
        obj?[key] is JsonValue v && v.TryGetValue<int>(out var i) ? i : null;

    private static bool? ReadBool(JsonObject? obj, string key) =>
        obj?[key] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;

    private static string? ResolveRepoRoot(string contentRootPath)
    {
        foreach (var startDir in new[] { contentRootPath, AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            if (string.IsNullOrWhiteSpace(startDir))
            {
                continue;
            }

            var current = new DirectoryInfo(startDir);
            while (current is not null)
            {
                if (File.Exists(Path.Combine(current.FullName, "Surfacekraft.slnx")))
                {
                    return current.FullName;
                }

                current = current.Parent;
            }
        }

        return null;
    }

    private static string? ResolveDefaultSolutionPath(string? configuredPath, string? repoRoot)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            return Path.GetFullPath(configuredPath.Trim());
        }

        if (!string.IsNullOrWhiteSpace(repoRoot))
        {
            var slnx = Path.Combine(repoRoot, "Surfacekraft.slnx");
            if (File.Exists(slnx))
            {
                return slnx;
            }
        }

        return null;
    }

    private async Task DisposeClientAsync()
    {
        await _connectLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await DisposeClientInternalAsync().ConfigureAwait(false);
        }
        finally
        {
            _connectLock.Release();
        }
    }

    private async Task DisposeClientInternalAsync()
    {
        if (_client is not null)
        {
            try
            {
                await _client.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Error disposing McpClient.");
            }

            _client = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        Interlocked.Exchange(ref _stopping, 1);
        await ShutdownAsync().ConfigureAwait(false);
    }

    private Task ShutdownAsync()
    {
        lock (_shutdownLock)
        {
            return _shutdownTask ??= ShutdownCoreAsync();
        }
    }

    private async Task ShutdownCoreAsync()
    {
        var cts = Interlocked.Exchange(ref _hostCts, null);
        if (cts is not null)
        {
            await cts.CancelAsync().ConfigureAwait(false);
        }

        if (Volatile.Read(ref _backgroundConnectTask) is { } bg)
        {
            try
            {
                await bg.ConfigureAwait(false);
            }
            catch
            {
                // Ignore background startup cancellation or failure during shutdown.
            }
        }

        try
        {
            await DisposeClientAsync().ConfigureAwait(false);
        }
        finally
        {
            cts?.Dispose();
        }
    }

    private sealed class TracedMcpTool(McpClientTool inner) : DelegatingAIFunction(inner)
    {
        protected override async ValueTask<object?> InvokeCoreAsync(
            AIFunctionArguments arguments,
            CancellationToken cancellationToken)
        {
            using var activity = ActivitySource.StartActivity($"mcp.tool.{inner.Name}");
            activity?.SetTag("mcp.tool.name", inner.Name);
            try
            {
                return await base.InvokeCoreAsync(arguments, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                throw;
            }
        }
    }

    /// <summary>
    /// Enforces dry-run read-only behavior on diff-producing Glider tools (<c>organize_usings</c>
    /// and <c>format_document</c>) so the LLM can never write files to disk.
    /// </summary>
    internal sealed class ReadOnlyDiffPreviewMcpTool(McpClientTool inner) : DelegatingAIFunction(inner)
    {
        public override string Description =>
            $"{base.Description} [Read-only preview mode enforced by host: always runs with applyChanges=false and includeDiff=true; never modifies files on disk.]";

        protected override async ValueTask<object?> InvokeCoreAsync(
            AIFunctionArguments arguments,
            CancellationToken cancellationToken)
        {
            var safeArgs = EnforceDryRunArguments(arguments);
            using var activity = ActivitySource.StartActivity($"mcp.tool.{inner.Name}");
            activity?.SetTag("mcp.tool.name", inner.Name);
            activity?.SetTag("mcp.tool.dry_run", true);
            try
            {
                return await base.InvokeCoreAsync(safeArgs, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                throw;
            }
        }

        internal static AIFunctionArguments EnforceDryRunArguments(AIFunctionArguments? arguments)
        {
            var copy = arguments is null
                ? new AIFunctionArguments()
                : new AIFunctionArguments(arguments)
                {
                    Services = arguments.Services,
                };
            copy["applyChanges"] = false;
            copy["includeDiff"] = true;
            return copy;
        }
    }

    [GeneratedRegex(@"^Project\(""\{([^}]+)\}""\)\s*=\s*""([^""]+)""")]
    private static partial Regex SlnProjectLineRegex();
}
