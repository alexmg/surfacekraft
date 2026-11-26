using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace A2uiPlayground.Sample;

/// <summary>
/// Manages a long-lived stdio MCP connection to the repo-local <c>roslyn-codelens-mcp</c> tool,
/// exposes a strictly read-only subset of <see cref="AIFunction"/> analysis tools to the LLM,
/// records <see cref="McpActivitySourceName"/> spans, and provides typed solution lifecycle helpers
/// for Playground REST endpoints.
/// </summary>
public sealed partial class RoslynCodeLensMcpService : IRoslynCodeLensService, IHostedService, IAsyncDisposable
{
    public const string McpActivitySourceName = "A2UI.Playground.Mcp";

    public static readonly ActivitySource ActivitySource = new(McpActivitySourceName);

    /// <summary>
    /// Strictly read-only tools exposed to the chat model via <see cref="AnalysisTools"/>.
    /// Excludes solution-mutating and trust tools as well as code-refactoring tools.
    /// </summary>
    public static readonly IReadOnlySet<string> ReadOnlyLlmToolAllowlist = new HashSet<string>(StringComparer.Ordinal)
    {
        "get_project_health",
        "get_complexity_metrics",
        "find_large_classes",
        "find_god_objects",
        "find_unused_symbols",
        "find_naming_violations",
        "get_diagnostics",
        "get_project_dependencies",
        "find_circular_dependencies",
        "get_nuget_dependencies",
        "check_architecture",
        "get_source_generators",
        "get_di_registrations",
        "get_public_api_surface",
        "find_breaking_changes",
        "search_symbols",
        "get_symbol_context",
        "get_type_hierarchy",
        "get_type_overview",
        "get_file_overview",
        "find_implementations",
        "find_references",
        "find_callers",
        "get_call_graph",
        "get_method_source",
        "find_async_violations",
        "find_disposable_misuse",
        "find_reflection_usage",
        "find_obsolete_usage",
        "find_uncovered_symbols",
        "get_test_summary",
        "find_tests_for_symbol",
        "generate_test_skeleton",
        "list_solutions",
        "list_trusted_paths",
    };

    /// <summary>
    /// Lifecycle tools registered on the MCP server for explicit UI/REST calls only;
    /// still excludes mutating refactoring tools (<c>apply_code_action</c>, <c>rename_symbol</c>,
    /// <c>change_signature</c>, <c>revoke_trust</c>, <c>rebuild_solution</c>).
    /// </summary>
    private static readonly string[] ServerToolsAllowlist =
    [
        .. ReadOnlyLlmToolAllowlist,
        "load_solution",
        "get_task_status",
        "set_active_solution",
        "unload_solution",
        "trust_solution",
    ];

    private static readonly string ServerToolsCsv = string.Join(",", ServerToolsAllowlist);

    private readonly PlaygroundOptions _options;
    private readonly IHostEnvironment _environment;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<RoslynCodeLensMcpService> _logger;
    private readonly SemaphoreSlim _connectLock = new(1, 1);

    private McpClient? _client;
    private Task? _backgroundConnectTask;
    private CancellationTokenSource? _hostCts;
    private IReadOnlyList<AIFunction> _analysisTools = [];
    private volatile CodeLensConnectionStatus _status = CodeLensConnectionStatus.Starting;
    private volatile string? _statusMessage;
    private volatile string? _activeSolutionPath;
    private string? _defaultSolutionPath;
    private string? _repoRoot;
    private int _disposed;

    public RoslynCodeLensMcpService(
        PlaygroundOptions options,
        IHostEnvironment environment,
        ILoggerFactory loggerFactory)
    {
        _options = options;
        _environment = environment;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<RoslynCodeLensMcpService>();

        _repoRoot = ResolveRepoRoot(_environment.ContentRootPath);
        _defaultSolutionPath = ResolveDefaultSolutionPath(_options.CodeLens.SolutionPath, _repoRoot);
        _activeSolutionPath = _defaultSolutionPath;

        if (!_options.CodeLens.Enabled)
        {
            _status = CodeLensConnectionStatus.Disabled;
            _statusMessage = "Roslyn CodeLens MCP integration is disabled (CODELENS_ENABLED=false).";
        }
    }

    public CodeLensConnectionStatus Status => _status;
    public string? StatusMessage => _statusMessage;
    public string? ActiveSolutionPath => _activeSolutionPath;
    public IReadOnlyList<AIFunction> AnalysisTools => _analysisTools;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_options.CodeLens.Enabled)
        {
            return Task.CompletedTask;
        }

        _hostCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        // Connect in the background so host HTTP startup is immediate while Roslyn loads workspaces.
        _backgroundConnectTask = Task.Run(() => EnsureConnectedCoreAsync(_hostCts.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_hostCts is not null)
        {
            await _hostCts.CancelAsync().ConfigureAwait(false);
        }

        await DisposeClientAsync().ConfigureAwait(false);
    }

    public async Task EnsureConnectedAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.CodeLens.Enabled)
        {
            return;
        }

        if (_client is not null && _status == CodeLensConnectionStatus.Ready)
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
                // Handled below via EnsureConnectedCoreAsync.
            }
        }

        if (_client is null || _status != CodeLensConnectionStatus.Ready)
        {
            await EnsureConnectedCoreAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<CodeLensSolutionState> GetSolutionStateAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.CodeLens.Enabled)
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

    public async Task<CodeLensTaskStartResult> StartLoadSolutionAsync(
        string path,
        IReadOnlyList<string>? include = null,
        IReadOnlyList<string>? rootProjects = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var fullPath = Path.GetFullPath(path.Trim());
        if (!File.Exists(fullPath))
        {
            var errState = await GetSolutionStateAsync(cancellationToken).ConfigureAwait(false);
            return new CodeLensTaskStartResult(false, null, $"Solution file not found: {fullPath}", errState);
        }

        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        if (_client is null)
        {
            var errState = BuildEmptyState();
            return new CodeLensTaskStartResult(false, null, _statusMessage ?? "Roslyn CodeLens MCP server is unavailable.", errState);
        }

        var args = new Dictionary<string, object?>
        {
            ["path"] = fullPath,
            ["background"] = true,
        };
        if (include is { Count: > 0 })
        {
            args["include"] = include.ToArray();
        }

        if (rootProjects is { Count: > 0 })
        {
            args["rootProjects"] = rootProjects.ToArray();
        }

        using var activity = ActivitySource.StartActivity("mcp.tool.load_solution");
        activity?.SetTag("mcp.solution.path", fullPath);

        try
        {
            var callResult = await _client.CallToolAsync("load_solution", args, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            var json = ExtractJsonObject(callResult);
            var isError = callResult.IsError == true;

            var taskId = ReadString(json, "taskId");
            if (!isError && !string.IsNullOrEmpty(taskId))
            {
                var state = await FetchStateFromMcpAsync(_client, cancellationToken).ConfigureAwait(false);
                return new CodeLensTaskStartResult(true, taskId, null, state);
            }

            if (!isError)
            {
                // Synchronous instant activation (solution already loaded without filter).
                _activeSolutionPath = fullPath;
                var state = await FetchStateFromMcpAsync(_client, cancellationToken).ConfigureAwait(false);
                return new CodeLensTaskStartResult(true, null, null, state);
            }

            var errMsg = ExtractErrorMessage(callResult, json) ?? "Failed to start solution load.";
            activity?.SetStatus(ActivityStatusCode.Error, errMsg);
            var curState = await FetchStateFromMcpAsync(_client, cancellationToken).ConfigureAwait(false);
            return new CodeLensTaskStartResult(false, null, errMsg, curState);
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            _logger.LogWarning(ex, "load_solution failed for {Path}", fullPath);
            var curState = BuildEmptyState();
            return new CodeLensTaskStartResult(false, null, ex.Message, curState);
        }
    }

    public async Task<CodeLensTaskPollResult> GetTaskStatusAsync(
        string taskId,
        int waitSeconds = 1,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(taskId);
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        if (_client is null)
        {
            return new CodeLensTaskPollResult(
                "Failed",
                0,
                0,
                0,
                null,
                _statusMessage ?? "Roslyn CodeLens MCP server is unavailable.",
                null);
        }

        using var activity = ActivitySource.StartActivity("mcp.tool.get_task_status");
        var args = new Dictionary<string, object?>
        {
            ["taskId"] = taskId,
            ["waitSeconds"] = Math.Clamp(waitSeconds, 0, 50),
        };

        var result = await _client.CallToolAsync("get_task_status", args, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var json = ExtractJsonObject(result);
        var status = ReadString(json, "status") ?? (result.IsError == true ? "Failed" : "Running");
        var elapsedMs = ReadLong(json, "elapsedMs") ?? ReadLong(json, "elapsedMilliseconds") ?? 0;
        var payload = json?["result"] as JsonObject ?? json;
        var loaded = ReadInt(payload, "loadedCount")
            ?? ReadInt(payload, "loadedProjects")
            ?? (payload?["projects"] as JsonArray)?.Count
            ?? 0;
        var total = ReadInt(payload, "totalProjects") ?? loaded;
        var message = ReadString(payload, "message") ?? ReadString(json, "message");
        var error = result.IsError == true
            ? ExtractErrorMessage(result, json)
            : ReadString(json, "error") ?? ReadString(payload, "error");
        var isTrusted = ReadBool(payload, "isTrusted") ?? ReadBool(payload, "trusted");

        if (string.Equals(status, "Succeeded", StringComparison.OrdinalIgnoreCase))
        {
            var loadedPath = ReadString(payload, "path") ?? ReadString(payload, "solutionPath");
            if (!string.IsNullOrWhiteSpace(loadedPath))
            {
                _activeSolutionPath = loadedPath;
            }
        }

        return new CodeLensTaskPollResult(status, elapsedMs, loaded, total, message, error, isTrusted);
    }

    public async Task<CodeLensOperationResult> SetActiveSolutionAsync(
        string nameOrPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nameOrPath);
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        if (_client is null)
        {
            return new CodeLensOperationResult(false, _statusMessage ?? "MCP unavailable", BuildEmptyState());
        }

        using var activity = ActivitySource.StartActivity("mcp.tool.set_active_solution");
        var result = await _client.CallToolAsync(
                "set_active_solution",
                new Dictionary<string, object?> { ["name"] = nameOrPath },
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var json = ExtractJsonObject(result);
        var ok = result.IsError != true;
        var err = ok ? null : ExtractErrorMessage(result, json);
        var state = await FetchStateFromMcpAsync(_client, cancellationToken).ConfigureAwait(false);
        return new CodeLensOperationResult(ok, err, state);
    }

    public async Task<CodeLensOperationResult> UnloadSolutionAsync(
        string nameOrPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nameOrPath);
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        if (_client is null)
        {
            return new CodeLensOperationResult(false, _statusMessage ?? "MCP unavailable", BuildEmptyState());
        }

        using var activity = ActivitySource.StartActivity("mcp.tool.unload_solution");
        var result = await _client.CallToolAsync(
                "unload_solution",
                new Dictionary<string, object?> { ["name"] = nameOrPath },
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var json = ExtractJsonObject(result);
        var ok = result.IsError != true;
        var err = ok ? null : ExtractErrorMessage(result, json);
        var state = await FetchStateFromMcpAsync(_client, cancellationToken).ConfigureAwait(false);
        return new CodeLensOperationResult(ok, err, state);
    }

    public async Task<CodeLensOperationResult> TrustSolutionAsync(
        string path,
        string scope = "session",
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var normalizedScope = scope is "persistent" or "addRoot" ? scope : "session";

        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        if (_client is null)
        {
            return new CodeLensOperationResult(false, _statusMessage ?? "MCP unavailable", BuildEmptyState());
        }

        using var activity = ActivitySource.StartActivity("mcp.tool.trust_solution");
        activity?.SetTag("mcp.trust.scope", normalizedScope);
        var result = await _client.CallToolAsync(
                "trust_solution",
                new Dictionary<string, object?>
                {
                    ["path"] = Path.GetFullPath(path),
                    ["scope"] = normalizedScope,
                },
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var json = ExtractJsonObject(result);
        var ok = result.IsError != true;
        var err = ok ? null : ExtractErrorMessage(result, json);
        var state = await FetchStateFromMcpAsync(_client, cancellationToken).ConfigureAwait(false);
        return new CodeLensOperationResult(ok, err, state);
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
            _logger.LogDebug(ex, "Lightweight solution manifest pre-scan failed for {Path}", path);
        }

        return new SolutionManifestScan(0, []);
    }

    private async Task EnsureConnectedCoreAsync(CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _disposed) != 0 || !_options.CodeLens.Enabled)
        {
            return;
        }

        await _connectLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_client is not null && _status == CodeLensConnectionStatus.Ready)
            {
                return;
            }

            await DisposeClientInternalAsync().ConfigureAwait(false);

            _status = CodeLensConnectionStatus.Starting;
            _statusMessage = "Connecting to Roslyn CodeLens MCP...";

            var (command, arguments, workDir) = BuildCommandSpec();
            var transportOptions = new StdioClientTransportOptions
            {
                Name = "roslyn-codelens-mcp",
                Command = command,
                Arguments = arguments,
                WorkingDirectory = workDir,
                StandardErrorLines = line =>
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        _logger.LogDebug("[roslyn-codelens-mcp] {Line}", line);
                    }
                },
            };

            var transport = new StdioClientTransport(transportOptions, _loggerFactory);
            var client = await McpClient.CreateAsync(transport, loggerFactory: _loggerFactory, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            var tools = await client.ListToolsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            var readOnlyTools = tools
                .Where(t => ReadOnlyLlmToolAllowlist.Contains(t.Name))
                .OrderBy(t => t.Name, StringComparer.Ordinal)
                .Select(t => (AIFunction)new TracedMcpTool(t))
                .ToList();

            _client = client;
            _analysisTools = readOnlyTools;
            _status = CodeLensConnectionStatus.Ready;
            _statusMessage = $"Connected ({readOnlyTools.Count} read-only tools)";

            await FetchStateFromMcpAsync(client, cancellationToken).ConfigureAwait(false);

            _logger.LogInformation(
                "Roslyn CodeLens MCP connected: command={Command}, analysisTools={ToolCount}, defaultSolution={Solution}",
                command,
                readOnlyTools.Count,
                _defaultSolutionPath ?? "(none)");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _status = CodeLensConnectionStatus.Unavailable;
            _statusMessage = ex.Message;
            _analysisTools = [];
            _logger.LogWarning(ex, "Roslyn CodeLens MCP could not be started cleanly; continuing without live CodeLens tools.");
        }
        finally
        {
            _connectLock.Release();
        }
    }

    private (string Command, List<string> Arguments, string WorkingDirectory) BuildCommandSpec()
    {
        var workDir = _repoRoot ?? _environment.ContentRootPath;
        var configured = _options.CodeLens.McpCommand;
        if (!string.IsNullOrWhiteSpace(configured))
        {
            var args = new List<string> { "--tools", ServerToolsCsv };
            if (!string.IsNullOrWhiteSpace(_defaultSolutionPath))
            {
                args.Add(_defaultSolutionPath);
            }

            return (configured.Trim(), args, workDir);
        }

        var dotnetArgs = new List<string>
        {
            "tool",
            "run",
            "roslyn-codelens-mcp",
            "--allow-roll-forward",
            "--",
            "--tools",
            ServerToolsCsv,
        };
        if (!string.IsNullOrWhiteSpace(_defaultSolutionPath))
        {
            dotnetArgs.Add(_defaultSolutionPath);
        }

        return ("dotnet", dotnetArgs, workDir);
    }

    private async Task<CodeLensSolutionState> FetchStateFromMcpAsync(
        McpClient client,
        CancellationToken cancellationToken)
    {
        try
        {
            var listTask = client.CallToolAsync("list_solutions", new Dictionary<string, object?>(), cancellationToken: cancellationToken);
            var trustTask = client.CallToolAsync("list_trusted_paths", new Dictionary<string, object?>(), cancellationToken: cancellationToken);
            await Task.WhenAll(listTask.AsTask(), trustTask.AsTask()).ConfigureAwait(false);

            var solJson = ExtractJsonObject(await listTask.ConfigureAwait(false));
            var trustJson = ExtractJsonObject(await trustTask.ConfigureAwait(false));

            var trustedPaths = ExtractTrustedPaths(trustJson);
            var solutions = ExtractSolutions(solJson, trustedPaths);
            var active = solutions.FirstOrDefault(s => s.IsActive) ?? solutions.FirstOrDefault();
            if (active is not null)
            {
                _activeSolutionPath = active.Path;
            }

            return new CodeLensSolutionState(
                Status: _status,
                StatusMessage: _statusMessage,
                DefaultSolutionPath: _defaultSolutionPath,
                ActiveSolution: active,
                Solutions: solutions,
                TrustedPaths: trustedPaths);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to query MCP solution/trust state; marking connection unavailable.");
            _status = CodeLensConnectionStatus.Unavailable;
            _statusMessage = ex.Message;
            return BuildEmptyState();
        }
    }

    private CodeLensSolutionState BuildEmptyState() => new(
        Status: _status,
        StatusMessage: _statusMessage,
        DefaultSolutionPath: _defaultSolutionPath,
        ActiveSolution: null,
        Solutions: [],
        TrustedPaths: []);

    private List<string> ExtractTrustedPaths(JsonObject? trustJson)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (trustJson is null)
        {
            return [];
        }

        foreach (var key in new[] { "sessionPaths", "persistentPaths", "trustedRoots", "trustedPaths", "paths" })
        {
            if (trustJson[key] is JsonArray arr)
            {
                foreach (var item in arr)
                {
                    if (item is JsonValue jv && jv.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s))
                    {
                        paths.Add(s);
                    }
                }
            }
        }

        return paths.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private List<CodeLensSolutionInfo> ExtractSolutions(JsonObject? solJson, IReadOnlyList<string> trustedPaths)
    {
        var result = new List<CodeLensSolutionInfo>();
        if (solJson is null)
        {
            return result;
        }

        var items = solJson["items"] as JsonArray ?? solJson["solutions"] as JsonArray;
        if (items is null)
        {
            return result;
        }

        foreach (var node in items)
        {
            if (node is not JsonObject obj)
            {
                continue;
            }

            var path = ReadString(obj, "path") ?? ReadString(obj, "solutionPath");
            if (string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            var name = ReadString(obj, "name") ?? Path.GetFileName(path);
            var isActive = ReadBool(obj, "isActive") ?? ReadBool(obj, "active") ?? false;
            var projects = new List<string>();
            if (obj["projects"] is JsonArray projArr)
            {
                foreach (var p in projArr)
                {
                    if (p is JsonValue pv && pv.TryGetValue<string>(out var ps))
                    {
                        projects.Add(ps);
                    }
                    else if (p is JsonObject po)
                    {
                        var pname = ReadString(po, "name") ?? ReadString(po, "assemblyName");
                        if (!string.IsNullOrWhiteSpace(pname))
                        {
                            projects.Add(pname);
                        }
                    }
                }
            }

            var projCount = ReadInt(obj, "projectCount")
                ?? ReadInt(obj, "loadedCount")
                ?? (projects.Count > 0 ? projects.Count : ScanSolutionManifest(path).ProjectCount);

            var isTrusted = ReadBool(obj, "isTrusted")
                ?? ReadBool(obj, "trusted")
                ?? IsPathTrusted(path, trustedPaths);

            result.Add(new CodeLensSolutionInfo(
                Name: name,
                Path: path,
                IsActive: isActive,
                IsTrusted: isTrusted,
                ProjectCount: projCount,
                Projects: projects));
        }

        return result;
    }

    private static bool IsPathTrusted(string path, IReadOnlyList<string> trustedPaths)
    {
        var normalized = Path.GetFullPath(path);
        foreach (var tp in trustedPaths)
        {
            if (string.IsNullOrWhiteSpace(tp))
            {
                continue;
            }

            var normTrust = Path.GetFullPath(tp);
            if (string.Equals(normalized, normTrust, StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith(normTrust.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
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
        var fromJson = ReadString(json, "error") ?? ReadString(json, "message") ?? ReadString(json, "detail");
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

    private static long? ReadLong(JsonObject? obj, string key) =>
        obj?[key] is JsonValue v && v.TryGetValue<long>(out var l) ? l : null;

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
                if (File.Exists(Path.Combine(current.FullName, ".config", "dotnet-tools.json")))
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
            var slnx = Path.Combine(repoRoot, "a2ui-agent-dotnet.slnx");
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

        if (_hostCts is not null)
        {
            await _hostCts.CancelAsync().ConfigureAwait(false);
            _hostCts.Dispose();
        }

        await DisposeClientAsync().ConfigureAwait(false);
        _connectLock.Dispose();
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

    [GeneratedRegex(@"^Project\(""\{([^}]+)\}""\)\s*=\s*""([^""]+)""")]
    private static partial Regex SlnProjectLineRegex();
}
