using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Surfacekraft.A2ui.Playground.Catalogs;
using Surfacekraft.A2ui.Playground.CodeAnalyzer;
using Surfacekraft.A2ui.Playground.Configuration;
using Surfacekraft.McpApps;
using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Playground.Mcp;

/// <summary>
/// Unified registry &amp; connection manager over built-in Glider MCP, appsettings-seeded MCP servers,
/// and user-configured MCP servers persisted to a local user-profile JSON file.
/// </summary>
public sealed class McpServerRegistryService : IMcpServerRegistry, IMcpAppHostBackend, IHostedService, IAsyncDisposable
{
    public const string BuiltInGliderId = "glider";
    public const string BuiltInMcpAppsDemoId = "mcp-apps-demo";
    public const string BuiltInMcpAppsDemoName = "MCP Apps Demo (Feature Flags)";
    internal const string BuiltInInProcessCommand = "in-process://mcp-apps-demo";

    private static readonly JsonSerializerOptions StorageJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly PlaygroundOptions _options;
    private readonly ICodeAnalyzerMcpService _analyzerService;
    private readonly IMcpClientFactory _clientFactory;
    private readonly ILogger<McpServerRegistryService> _logger;
    private readonly IMcpAppHostRegistry? _mcpAppRegistry;
    private readonly IMcpAppResourceCache? _mcpAppResourceCache;
    private readonly IMcpAppSessionAccessor? _mcpAppSessionAccessor;
    private readonly McpAppHostOptions _mcpAppOptions;
    private readonly string _configPath;

    private readonly Lock _stateLock = new();
    private readonly SemaphoreSlim _persistLock = new(1, 1);

    private readonly Dictionary<string, ManagedServer> _servers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, McpServerOverride> _overrides = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _serverOrder = [];

    private CancellationTokenSource? _hostCts;
    private Task? _backgroundStartupTask;
    private int _disposed;

    public McpServerRegistryService(
        PlaygroundOptions options,
        ICodeAnalyzerMcpService analyzerService,
        IMcpClientFactory clientFactory,
        ILogger<McpServerRegistryService> logger,
        IMcpAppHostRegistry? mcpAppRegistry = null,
        McpAppHostOptions? mcpAppOptions = null,
        IMcpAppSessionAccessor? mcpAppSessionAccessor = null,
        IMcpAppResourceCache? mcpAppResourceCache = null)
    {
        _options = options;
        _analyzerService = analyzerService;
        _clientFactory = clientFactory;
        _logger = logger;
        _mcpAppRegistry = mcpAppRegistry;
        _mcpAppResourceCache = mcpAppResourceCache;
        _mcpAppSessionAccessor = mcpAppSessionAccessor;
        _mcpAppOptions = mcpAppOptions ?? new McpAppHostOptions();
        _configPath = options.Mcp.ResolveConfigPath();

        InitializeFromConfig();
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return Task.CompletedTask;
        }

        _hostCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var hostToken = _hostCts.Token;

        List<ManagedServer> toConnect;
        lock (_stateLock)
        {
            toConnect = _serverOrder
                .Select(id => _servers[id])
                .Where(s => GetEffectiveEnabled(s))
                .ToList();
        }

        if (toConnect.Count > 0)
        {
            _backgroundStartupTask = Task.Run(
                async () =>
                {
                    var tasks = toConnect.Select(s => ConnectManagedServerSafeAsync(s, hostToken));
                    await Task.WhenAll(tasks).ConfigureAwait(false);
                },
                CancellationToken.None);
        }

        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await ShutdownAsync(cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        await ShutdownAsync(CancellationToken.None).ConfigureAwait(false);
        _persistLock.Dispose();
    }

    public McpRegistrySnapshot GetSnapshot()
    {
        lock (_stateLock)
        {
            var collisionCounts = ComputeEnabledToolNameCountsLocked();
            var list = new List<McpServerSnapshot>(1 + _serverOrder.Count)
            {
                BuildGliderSnapshotLocked(collisionCounts),
            };

            foreach (var id in _serverOrder)
            {
                if (_servers.TryGetValue(id, out var managed))
                {
                    list.Add(BuildManagedSnapshotLocked(managed, collisionCounts));
                }
            }

            return new McpRegistrySnapshot(
                AllowStdio: _options.Mcp.AllowStdio,
                ConnectTimeoutSeconds: _options.Mcp.ConnectTimeoutSeconds,
                ToolTimeoutSeconds: _options.Mcp.ToolTimeoutSeconds,
                ConfigPath: _configPath,
                Servers: list);
        }
    }

    public McpActiveToolset GetActiveToolset(string catalogId, bool includeMcpApps = true)
    {
        var candidates = new List<(string ServerId, string ServerName, McpServerOrigin Origin, string? Instructions, string RawName, AIFunction Function, bool IsCustomTraced, McpAppToolMetadata? UiMetadata)>();
        var activeServerOrder = new List<(string Id, string Name, McpServerOrigin Origin, string? Instructions)>();
        var seenServers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        lock (_stateLock)
        {
            // 1. Built-in Glider
            var gliderEnabled = GetGliderEffectiveEnabledLocked();
            var gliderScope = GetGliderEffectiveScopeLocked();
            var gliderDisabled = GetGliderDisabledToolsLocked();
            if (gliderEnabled &&
                ScopeMatchesCatalog(gliderScope, catalogId) &&
                _analyzerService.Status == CodeAnalyzerConnectionStatus.Ready &&
                _analyzerService.AnalysisTools.Count > 0)
            {
                var gliderInstructions = _overrides.TryGetValue(BuiltInGliderId, out var gliderOv)
                    ? gliderOv.Instructions
                    : null;
                foreach (var tool in _analyzerService.AnalysisTools)
                {
                    if (gliderDisabled.Contains(tool.Name))
                    {
                        continue;
                    }

                    if (seenServers.Add(BuiltInGliderId))
                    {
                        activeServerOrder.Add((BuiltInGliderId, GliderMcpService.ProviderDisplayName, McpServerOrigin.BuiltIn, gliderInstructions));
                    }

                    candidates.Add((BuiltInGliderId, GliderMcpService.ProviderDisplayName, McpServerOrigin.BuiltIn, gliderInstructions, tool.Name, tool, false, null));
                }
            }

            // 2. Seeded & User servers
            foreach (var id in _serverOrder)
            {
                if (!_servers.TryGetValue(id, out var managed))
                {
                    continue;
                }

                if (!GetEffectiveEnabled(managed) ||
                    managed.Status != McpServerConnectionStatus.Ready ||
                    !ScopeMatchesCatalog(GetEffectiveScope(managed), catalogId) ||
                    managed.Tools.Count == 0)
                {
                    continue;
                }

                var disabled = GetEffectiveDisabledTools(managed);
                var instructions = GetEffectiveInstructions(managed);
                foreach (var tool in managed.Tools)
                {
                    if (disabled.Contains(tool.Name))
                    {
                        continue;
                    }

                    if (!McpAppToolFilter.IsVisibleToModel(tool.UiMetadata))
                    {
                        continue;
                    }

                    if (!includeMcpApps && tool.UiMetadata is not null)
                    {
                        continue;
                    }

                    if (seenServers.Add(managed.Definition.Id))
                    {
                        activeServerOrder.Add((managed.Definition.Id, managed.Definition.Name, managed.Origin, instructions));
                    }

                    candidates.Add((managed.Definition.Id, managed.Definition.Name, managed.Origin, instructions, tool.Name, tool.Function, true, tool.UiMetadata));
                }
            }
        }

        if (candidates.Count == 0)
        {
            return new McpActiveToolset([], new Dictionary<string, McpToolAttribution>(StringComparer.Ordinal), []);
        }

        var nameCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var c in candidates)
        {
            nameCounts[c.RawName] = nameCounts.GetValueOrDefault(c.RawName) + 1;
        }

        var tools = new List<AIFunction>(candidates.Count);
        var attribution = new Dictionary<string, McpToolAttribution>(StringComparer.Ordinal);
        var exposedByServer = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var c in candidates)
        {
            var exposedName = nameCounts[c.RawName] > 1
                ? $"{c.ServerId}__{c.RawName}"
                : c.RawName;

            AIFunction exposedFn;
            if (string.Equals(exposedName, c.Function.Name, StringComparison.Ordinal))
            {
                exposedFn = c.Function;
            }
            else if (c.Function is TracedCustomMcpTool traced)
            {
                exposedFn = traced.WithExposedName(exposedName);
            }
            else
            {
                exposedFn = new RenamedAIFunction(c.Function, exposedName);
            }

            if (c.UiMetadata is { } uiMetadata && _mcpAppRegistry is not null)
            {
                var capturedServerId = c.ServerId;
                exposedFn = new McpAppToolWrapper(
                    innerFunction: exposedFn,
                    serverId: c.ServerId,
                    serverName: c.ServerName,
                    rawToolName: c.RawName,
                    toolMetadata: uiMetadata,
                    resourceLoader: (uri, ct) => ReadResourceAsync(capturedServerId, uri, ct),
                    registry: _mcpAppRegistry,
                    options: _mcpAppOptions,
                    logger: _logger,
                    sessionAccessor: _mcpAppSessionAccessor);
            }

            tools.Add(exposedFn);
            attribution[exposedName] = new McpToolAttribution(c.ServerId, c.ServerName, c.RawName, exposedName);

            if (!exposedByServer.TryGetValue(c.ServerId, out var list))
            {
                list = [];
                exposedByServer[c.ServerId] = list;
            }

            list.Add(exposedName);
        }

        var summaries = activeServerOrder
            .Where(s => exposedByServer.ContainsKey(s.Id))
            .Select(s => new McpActiveServerSummary(
                Id: s.Id,
                Name: s.Name,
                Origin: s.Origin,
                Instructions: s.Instructions,
                ExposedToolNames: exposedByServer[s.Id]))
            .ToList();

        return new McpActiveToolset(tools, attribution, summaries);
    }

    public Task<McpAppToolDescriptor?> FindToolAsync(
        string serverId,
        string toolName,
        CancellationToken cancellationToken = default)
    {
        lock (_stateLock)
        {
            if (!_servers.TryGetValue(serverId, out var managed) ||
                managed.Status != McpServerConnectionStatus.Ready ||
                !GetEffectiveEnabled(managed))
            {
                return Task.FromResult<McpAppToolDescriptor?>(null);
            }

            var disabled = GetEffectiveDisabledTools(managed);
            if (disabled.Contains(toolName))
            {
                return Task.FromResult<McpAppToolDescriptor?>(null);
            }

            var tool = managed.Tools.FirstOrDefault(t => string.Equals(t.Name, toolName, StringComparison.Ordinal));
            if (tool is null)
            {
                return Task.FromResult<McpAppToolDescriptor?>(null);
            }

            return Task.FromResult<McpAppToolDescriptor?>(new McpAppToolDescriptor(
                ServerId: managed.Definition.Id,
                ServerName: managed.Definition.Name,
                ToolName: tool.Name,
                ReadOnlyHint: tool.ReadOnlyHint,
                DestructiveHint: tool.DestructiveHint,
                IsVisibleToApp: tool.UiMetadata?.IsVisibleToApp ?? true));
        }
    }

    public async Task<McpAppToolExecutionResult> CallToolAsync(
        string serverId,
        string toolName,
        JsonObject? arguments,
        CancellationToken cancellationToken = default)
    {
        IMcpClientHandle? handle;
        lock (_stateLock)
        {
            handle = _servers.TryGetValue(serverId, out var managed) &&
                     managed.Status == McpServerConnectionStatus.Ready
                ? managed.Handle
                : null;
        }

        if (handle is null)
        {
            return new McpAppToolExecutionResult(null, IsError: true, ErrorMessage: $"MCP server '{serverId}' is not connected.");
        }

        return await handle.CallToolAsync(toolName, arguments, cancellationToken).ConfigureAwait(false);
    }

    public async Task<McpAppResourceSnapshot?> ReadResourceAsync(
        string serverId,
        string resourceUri,
        CancellationToken cancellationToken = default)
    {
        if (_mcpAppResourceCache is not null &&
            _mcpAppResourceCache.TryGet(serverId, resourceUri, out var cached) &&
            cached is not null)
        {
            return cached;
        }

        IMcpClientHandle? handle;
        lock (_stateLock)
        {
            handle = _servers.TryGetValue(serverId, out var managed) &&
                     managed.Status == McpServerConnectionStatus.Ready
                ? managed.Handle
                : null;
        }

        if (handle is null)
        {
            return null;
        }

        var snapshot = await handle.ReadResourceAsync(resourceUri, cancellationToken).ConfigureAwait(false);
        if (snapshot is not null)
        {
            _mcpAppResourceCache?.Set(serverId, resourceUri, snapshot);
        }

        return snapshot;
    }

    public async Task<McpAppResourceReadResult?> ReadRawResourceAsync(
        string serverId,
        string resourceUri,
        CancellationToken cancellationToken = default)
    {
        IMcpClientHandle? handle;
        lock (_stateLock)
        {
            handle = _servers.TryGetValue(serverId, out var managed) &&
                     managed.Status == McpServerConnectionStatus.Ready
                ? managed.Handle
                : null;
        }

        if (handle is null)
        {
            return null;
        }

        return await handle.ReadRawResourceAsync(resourceUri, cancellationToken).ConfigureAwait(false);
    }

    public McpToolAttribution? ResolveToolAttribution(string catalogId, string exposedToolName)
    {
        if (string.IsNullOrWhiteSpace(exposedToolName))
        {
            return null;
        }

        var toolset = GetActiveToolset(catalogId);
        return toolset.AttributionByExposedName.TryGetValue(exposedToolName, out var attr)
            ? attr
            : null;
    }

    public async Task<McpServerSnapshot> AddServerAsync(
        McpServerUpsertRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var definition = BuildDefinitionFromRequest(request, existing: null, explicitId: request.Id);
        ValidateDefinition(definition, enforceStdioPolicy: true);

        ManagedServer managed;
        lock (_stateLock)
        {
            if (string.Equals(definition.Id, BuiltInGliderId, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Server id 'glider' is reserved for the built-in Code Analyzer server.");
            }

            if (_servers.ContainsKey(definition.Id))
            {
                throw new InvalidOperationException($"An MCP server with id '{definition.Id}' already exists.");
            }

            managed = new ManagedServer(McpServerOrigin.User, definition)
            {
                Status = definition.Enabled ? McpServerConnectionStatus.Connecting : McpServerConnectionStatus.Disabled,
                StatusMessage = definition.Enabled ? "Connecting..." : "Disabled",
            };
            _servers[definition.Id] = managed;
            _serverOrder.Add(definition.Id);
        }

        await PersistConfigAsync(cancellationToken).ConfigureAwait(false);

        if (definition.Enabled)
        {
            await ConnectManagedServerSafeAsync(managed, cancellationToken).ConfigureAwait(false);
        }

        return GetServerSnapshotOrThrow(definition.Id);
    }

    public async Task<McpServerSnapshot> UpdateServerAsync(
        string id,
        McpServerUpsertRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(request);

        if (string.Equals(id, BuiltInGliderId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Built-in Glider server connection settings cannot be edited. Use toggle/scope/tool controls instead.");
        }

        ManagedServer managed;
        McpServerDefinition updated;
        lock (_stateLock)
        {
            if (!_servers.TryGetValue(id, out var existing))
            {
                throw new KeyNotFoundException($"MCP server '{id}' was not found.");
            }

            if (existing.Origin != McpServerOrigin.User)
            {
                throw new InvalidOperationException($"Seeded MCP server '{id}' connection settings are read-only. You can toggle enablement, catalog scope, and tools.");
            }

            updated = BuildDefinitionFromRequest(request, existing.Definition, explicitId: existing.Definition.Id);
            ValidateDefinition(updated, enforceStdioPolicy: true);

            existing.Definition = updated;
            existing.Status = updated.Enabled ? McpServerConnectionStatus.Connecting : McpServerConnectionStatus.Disabled;
            existing.StatusMessage = updated.Enabled ? "Reconnecting..." : "Disabled";
            managed = existing;
        }

        await PersistConfigAsync(cancellationToken).ConfigureAwait(false);

        if (updated.Enabled)
        {
            await ConnectManagedServerSafeAsync(managed, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await DisconnectManagedServerAsync(managed).ConfigureAwait(false);
        }

        return GetServerSnapshotOrThrow(id);
    }

    public async Task<McpServerSnapshot> PatchServerAsync(
        string id,
        McpServerPatchRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(request);

        if (string.Equals(id, BuiltInGliderId, StringComparison.OrdinalIgnoreCase))
        {
            lock (_stateLock)
            {
                if (!_overrides.TryGetValue(BuiltInGliderId, out var ov))
                {
                    ov = new McpServerOverride();
                    _overrides[BuiltInGliderId] = ov;
                }

                if (request.Enabled.HasValue)
                {
                    ov.Enabled = request.Enabled.Value;
                }

                if (!string.IsNullOrWhiteSpace(request.CatalogScope))
                {
                    ov.CatalogScope = McpJsonImportParser.ParseCatalogScope(request.CatalogScope, McpCatalogScope.CodeAnalyzer);
                }

                if (request.DisabledTools is not null)
                {
                    ov.DisabledTools = new HashSet<string>(
                        request.DisabledTools.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()),
                        StringComparer.Ordinal);
                }

                if (request.Instructions is not null)
                {
                    ov.Instructions = string.IsNullOrWhiteSpace(request.Instructions) ? null : request.Instructions.Trim();
                }
            }

            await PersistConfigAsync(cancellationToken).ConfigureAwait(false);
            return GetServerSnapshotOrThrow(BuiltInGliderId);
        }

        ManagedServer managed;
        bool shouldConnect = false;
        bool shouldDisconnect = false;

        lock (_stateLock)
        {
            if (!_servers.TryGetValue(id, out var existing))
            {
                throw new KeyNotFoundException($"MCP server '{id}' was not found.");
            }

            managed = existing;
            var wasEnabled = GetEffectiveEnabled(managed);

            if (managed.Origin == McpServerOrigin.User)
            {
                if (request.Enabled.HasValue)
                {
                    managed.Definition.Enabled = request.Enabled.Value;
                }

                if (!string.IsNullOrWhiteSpace(request.CatalogScope))
                {
                    managed.Definition.CatalogScope = McpJsonImportParser.ParseCatalogScope(request.CatalogScope, managed.Definition.CatalogScope);
                }

                if (request.DisabledTools is not null)
                {
                    managed.Definition.DisabledTools = new HashSet<string>(
                        request.DisabledTools.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()),
                        StringComparer.Ordinal);
                }

                if (request.Instructions is not null)
                {
                    managed.Definition.Instructions = string.IsNullOrWhiteSpace(request.Instructions) ? null : request.Instructions.Trim();
                }
            }
            else
            {
                if (!_overrides.TryGetValue(managed.Definition.Id, out var ov))
                {
                    ov = new McpServerOverride();
                    _overrides[managed.Definition.Id] = ov;
                }

                if (request.Enabled.HasValue)
                {
                    ov.Enabled = request.Enabled.Value;
                }

                if (!string.IsNullOrWhiteSpace(request.CatalogScope))
                {
                    ov.CatalogScope = McpJsonImportParser.ParseCatalogScope(request.CatalogScope, GetEffectiveScope(managed));
                }

                if (request.DisabledTools is not null)
                {
                    ov.DisabledTools = new HashSet<string>(
                        request.DisabledTools.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()),
                        StringComparer.Ordinal);
                }

                if (request.Instructions is not null)
                {
                    ov.Instructions = string.IsNullOrWhiteSpace(request.Instructions) ? null : request.Instructions.Trim();
                }
            }

            var isEnabled = GetEffectiveEnabled(managed);
            if (!wasEnabled && isEnabled)
            {
                shouldConnect = true;
                managed.Status = McpServerConnectionStatus.Connecting;
                managed.StatusMessage = "Connecting...";
            }
            else if (wasEnabled && !isEnabled)
            {
                shouldDisconnect = true;
                managed.Status = McpServerConnectionStatus.Disabled;
                managed.StatusMessage = "Disabled";
            }
        }

        await PersistConfigAsync(cancellationToken).ConfigureAwait(false);

        if (shouldConnect)
        {
            await ConnectManagedServerSafeAsync(managed, cancellationToken).ConfigureAwait(false);
        }
        else if (shouldDisconnect)
        {
            await DisconnectManagedServerAsync(managed).ConfigureAwait(false);
        }

        return GetServerSnapshotOrThrow(id);
    }

    public async Task<bool> DeleteServerAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        if (string.Equals(id, BuiltInGliderId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Built-in Glider server cannot be deleted.");
        }

        ManagedServer? removed;
        lock (_stateLock)
        {
            if (!_servers.TryGetValue(id, out removed))
            {
                return false;
            }

            if (removed.Origin != McpServerOrigin.User)
            {
                throw new InvalidOperationException($"Seeded MCP server '{id}' cannot be deleted. Disable it instead.");
            }

            _servers.Remove(id);
            _serverOrder.RemoveAll(x => string.Equals(x, id, StringComparison.OrdinalIgnoreCase));
            _overrides.Remove(id);
        }

        await DisconnectManagedServerAsync(removed).ConfigureAwait(false);
        await PersistConfigAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task<McpServerSnapshot> ReconnectServerAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        if (string.Equals(id, BuiltInGliderId, StringComparison.OrdinalIgnoreCase))
        {
            await _analyzerService.EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
            return GetServerSnapshotOrThrow(BuiltInGliderId);
        }

        ManagedServer managed;
        bool enabled;
        lock (_stateLock)
        {
            if (!_servers.TryGetValue(id, out var existing))
            {
                throw new KeyNotFoundException($"MCP server '{id}' was not found.");
            }

            managed = existing;
            enabled = GetEffectiveEnabled(managed);
            if (!enabled)
            {
                managed.Status = McpServerConnectionStatus.Disabled;
                managed.StatusMessage = "Disabled";
            }
            else
            {
                managed.Status = McpServerConnectionStatus.Connecting;
                managed.StatusMessage = "Reconnecting...";
            }
        }

        if (enabled)
        {
            await ConnectManagedServerSafeAsync(managed, cancellationToken).ConfigureAwait(false);
        }

        return GetServerSnapshotOrThrow(id);
    }

    public async Task<McpTestConnectionResult> TestConnectionAsync(
        McpServerUpsertRequest request,
        string? existingServerId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        McpServerDefinition? existingDef = null;
        if (!string.IsNullOrWhiteSpace(existingServerId))
        {
            lock (_stateLock)
            {
                if (_servers.TryGetValue(existingServerId, out var existing))
                {
                    existingDef = existing.Definition.Clone();
                }
            }
        }

        var sw = Stopwatch.StartNew();
        try
        {
            var definition = BuildDefinitionFromRequest(request, existingDef, explicitId: existingDef?.Id ?? request.Id);
            ValidateDefinition(definition, enforceStdioPolicy: true);

            var connectTimeout = TimeSpan.FromSeconds(_options.Mcp.ConnectTimeoutSeconds);
            var toolTimeout = TimeSpan.FromSeconds(_options.Mcp.ToolTimeoutSeconds);

            await using var handle = await _clientFactory
                .ConnectAsync(definition, connectTimeout, toolTimeout, cancellationToken)
                .ConfigureAwait(false);

            sw.Stop();
            var tools = handle.Tools
                .Select(t => new McpToolInfo(
                    Name: t.Name,
                    ExposedName: t.Name,
                    Title: t.Title,
                    Description: t.Description,
                    Enabled: !definition.DisabledTools.Contains(t.Name),
                    ReadOnlyHint: t.ReadOnlyHint,
                    DestructiveHint: t.DestructiveHint,
                    IdempotentHint: t.IdempotentHint,
                    OpenWorldHint: t.OpenWorldHint,
                    UiResourceUri: t.UiMetadata?.ResourceUri))
                .ToList();

            return new McpTestConnectionResult(
                Ok: true,
                Error: null,
                DurationMs: sw.ElapsedMilliseconds,
                Tools: tools,
                Warnings: handle.Warnings);
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new McpTestConnectionResult(
                Ok: false,
                Error: ex.Message,
                DurationMs: sw.ElapsedMilliseconds,
                Tools: [],
                Warnings: []);
        }
    }

    public async Task<McpImportJsonResult> ImportJsonAsync(
        McpImportJsonRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var mode = (request.ConflictMode ?? "preview").Trim().ToLowerInvariant();
        var previewOnly = mode is not ("skip" or "overwrite");
        var defaultScope = McpJsonImportParser.ParseCatalogScope(request.DefaultCatalogScope, McpCatalogScope.All);

        var (definitions, warnings, parseError) = McpJsonImportParser.Parse(request.Json, defaultScope);
        if (parseError is not null)
        {
            return new McpImportJsonResult(
                Ok: false,
                PreviewOnly: previewOnly,
                ImportedCount: 0,
                OverwrittenCount: 0,
                SkippedCount: 0,
                Items: [],
                Warnings: warnings,
                Error: parseError);
        }

        var items = new List<McpImportPreviewItem>(definitions.Count);
        var toConnect = new List<ManagedServer>();
        var imported = 0;
        var overwritten = 0;
        var skipped = 0;

        lock (_stateLock)
        {
            foreach (var def in definitions)
            {
                var exists = _servers.TryGetValue(def.Id, out var existing);
                var existingOrigin = exists ? existing!.Origin : (McpServerOrigin?)null;

                var summary = def.Transport == McpTransportKind.Stdio
                    ? $"{def.Command} {string.Join(' ', def.Args)}".Trim()
                    : def.Url ?? string.Empty;

                if (def.Transport == McpTransportKind.Stdio && !_options.Mcp.AllowStdio)
                {
                    warnings.Add($"Server '{def.Name}' uses stdio, which is disabled (PLAYGROUND_MCP_ALLOW_STDIO=false).");
                    items.Add(new McpImportPreviewItem(def.Id, def.Name, def.Transport, def.HttpMode, summary, exists, existingOrigin, "blocked"));
                    skipped++;
                    continue;
                }

                if (exists && existingOrigin != McpServerOrigin.User)
                {
                    warnings.Add($"Server '{def.Name}' conflicts with a {existingOrigin} server id '{def.Id}' and cannot be overwritten.");
                    items.Add(new McpImportPreviewItem(def.Id, def.Name, def.Transport, def.HttpMode, summary, true, existingOrigin, "blocked"));
                    skipped++;
                    continue;
                }

                string action;
                if (!exists)
                {
                    action = "create";
                }
                else if (mode == "overwrite")
                {
                    action = "overwrite";
                }
                else
                {
                    action = "skip";
                }

                items.Add(new McpImportPreviewItem(def.Id, def.Name, def.Transport, def.HttpMode, summary, exists, existingOrigin, action));

                if (previewOnly)
                {
                    continue;
                }

                if (action == "skip")
                {
                    skipped++;
                    continue;
                }

                if (action == "overwrite" && existing is not null)
                {
                    existing.Definition = def.Clone();
                    existing.Status = def.Enabled ? McpServerConnectionStatus.Connecting : McpServerConnectionStatus.Disabled;
                    existing.StatusMessage = def.Enabled ? "Connecting..." : "Disabled";
                    overwritten++;
                    toConnect.Add(existing);
                }
                else
                {
                    var managed = new ManagedServer(McpServerOrigin.User, def.Clone())
                    {
                        Status = def.Enabled ? McpServerConnectionStatus.Connecting : McpServerConnectionStatus.Disabled,
                        StatusMessage = def.Enabled ? "Connecting..." : "Disabled",
                    };
                    _servers[def.Id] = managed;
                    _serverOrder.Add(def.Id);
                    imported++;
                    toConnect.Add(managed);
                }
            }
        }

        if (!previewOnly && (imported > 0 || overwritten > 0))
        {
            await PersistConfigAsync(cancellationToken).ConfigureAwait(false);

            var connectTasks = toConnect.Select(async m =>
            {
                if (GetEffectiveEnabled(m))
                {
                    await ConnectManagedServerSafeAsync(m, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await DisconnectManagedServerAsync(m).ConfigureAwait(false);
                }
            });
            await Task.WhenAll(connectTasks).ConfigureAwait(false);
        }

        return new McpImportJsonResult(
            Ok: true,
            PreviewOnly: previewOnly,
            ImportedCount: imported,
            OverwrittenCount: overwritten,
            SkippedCount: skipped,
            Items: items,
            Warnings: warnings);
    }

    private void InitializeFromConfig()
    {
        lock (_stateLock)
        {
            // 0. Built-in MCP Apps Demo server (08-McpAppsServer over stdio)
            if (BuildBuiltInMcpAppsDemoDefinition() is { } demoDef)
            {
                var demoManaged = new ManagedServer(McpServerOrigin.BuiltIn, demoDef)
                {
                    Status = demoDef.Enabled ? McpServerConnectionStatus.Disconnected : McpServerConnectionStatus.Disabled,
                    StatusMessage = demoDef.Enabled ? "Pending connection" : "Disabled",
                };
                _servers[demoDef.Id] = demoManaged;
                _serverOrder.Add(demoDef.Id);
            }

            // 1. Seeded servers from appsettings.json
            foreach (var seed in _options.Mcp.Servers)
            {
                var def = ConvertSeededServer(seed);
                if (def is null)
                {
                    continue;
                }

                if (string.Equals(def.Id, BuiltInGliderId, StringComparison.OrdinalIgnoreCase) ||
                    _servers.ContainsKey(def.Id))
                {
                    _logger.LogWarning("Skipping seeded MCP server with duplicate or reserved id '{Id}'.", def.Id);
                    continue;
                }

                var managed = new ManagedServer(McpServerOrigin.Seeded, def)
                {
                    Status = def.Enabled ? McpServerConnectionStatus.Disconnected : McpServerConnectionStatus.Disabled,
                    StatusMessage = def.Enabled ? "Pending connection" : "Disabled",
                };
                _servers[def.Id] = managed;
                _serverOrder.Add(def.Id);
            }

            // 2. Persisted user servers & overrides from playground-mcp.json
            var persisted = LoadPersistedConfig();
            if (persisted is not null)
            {
                foreach (var (key, ov) in persisted.Overrides)
                {
                    if (!string.IsNullOrWhiteSpace(key) && ov is not null)
                    {
                        _overrides[key.Trim()] = ov;
                    }
                }

                foreach (var def in persisted.Servers)
                {
                    if (def is null || string.IsNullOrWhiteSpace(def.Name))
                    {
                        continue;
                    }

                    def.Id = McpSecretHelper.SlugifyId(string.IsNullOrWhiteSpace(def.Id) ? def.Name : def.Id);
                    if (string.Equals(def.Id, BuiltInGliderId, StringComparison.OrdinalIgnoreCase) ||
                        _servers.ContainsKey(def.Id))
                    {
                        continue;
                    }

                    NormalizeDefinitionCollections(def);
                    var managed = new ManagedServer(McpServerOrigin.User, def)
                    {
                        Status = def.Enabled ? McpServerConnectionStatus.Disconnected : McpServerConnectionStatus.Disabled,
                        StatusMessage = def.Enabled ? "Pending connection" : "Disabled",
                    };
                    _servers[def.Id] = managed;
                    _serverOrder.Add(def.Id);
                }

                // Update initial status on built-in & seeded servers with overrides
                foreach (var id in _serverOrder)
                {
                    var managed = _servers[id];
                    if (managed.Origin != McpServerOrigin.User)
                    {
                        var enabled = GetEffectiveEnabled(managed);
                        managed.Status = enabled ? McpServerConnectionStatus.Disconnected : McpServerConnectionStatus.Disabled;
                        managed.StatusMessage = enabled ? "Pending connection" : "Disabled";
                    }
                }
            }
        }
    }

    private McpServerDefinition? BuildBuiltInMcpAppsDemoDefinition()
    {
        if (!_options.McpAppsDemo.Enabled)
        {
            return null;
        }

        return new McpServerDefinition
        {
            Id = BuiltInMcpAppsDemoId,
            Name = BuiltInMcpAppsDemoName,
            Transport = McpTransportKind.Stdio,
            HttpMode = McpHttpMode.Auto,
            Enabled = true,
            CatalogScope = McpCatalogScope.Playground,
            Command = BuiltInInProcessCommand,
            Args = [],
        };
    }

    private McpServerDefinition? ConvertSeededServer(SeededMcpServerOptions seed)
    {
        var name = seed.Name?.Trim();
        var rawId = seed.Id?.Trim();
        if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(rawId))
        {
            return null;
        }

        var displayName = string.IsNullOrWhiteSpace(name) ? rawId! : name;
        var id = McpSecretHelper.SlugifyId(string.IsNullOrWhiteSpace(rawId) ? displayName : rawId);

        var transportRaw = seed.Transport?.Trim().ToLowerInvariant();
        var transport = transportRaw switch
        {
            "http" or "sse" or "streamablehttp" or "streamable-http" => McpTransportKind.Http,
            "stdio" => McpTransportKind.Stdio,
            _ => !string.IsNullOrWhiteSpace(seed.Url) ? McpTransportKind.Http : McpTransportKind.Stdio,
        };

        var httpMode = McpJsonImportParser.ParseHttpMode(seed.HttpTransportMode ?? seed.Transport);
        var scope = McpJsonImportParser.ParseCatalogScope(seed.CatalogScope, McpCatalogScope.All);

        var env = new Dictionary<string, string>(StringComparer.Ordinal);
        var secretEnv = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (seed.Env is not null)
        {
            foreach (var (k, v) in seed.Env)
            {
                env[k] = v ?? string.Empty;
                if (McpSecretHelper.IsSensitiveKey(k))
                {
                    secretEnv.Add(k);
                }
            }
        }

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var secretHeaders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (seed.Headers is not null)
        {
            foreach (var (k, v) in seed.Headers)
            {
                headers[k] = v ?? string.Empty;
                if (McpSecretHelper.IsSensitiveKey(k))
                {
                    secretHeaders.Add(k);
                }
            }
        }

        var disabled = new HashSet<string>(
            (seed.DisabledTools ?? []).Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()),
            StringComparer.Ordinal);

        return new McpServerDefinition
        {
            Id = id,
            Name = displayName,
            Transport = transport,
            HttpMode = httpMode,
            Enabled = seed.Enabled,
            CatalogScope = scope,
            Command = seed.Command?.Trim(),
            Args = seed.Args?.Where(a => a is not null).ToList() ?? [],
            WorkingDirectory = seed.WorkingDirectory?.Trim(),
            Env = env,
            SecretEnvKeys = secretEnv,
            Url = seed.Url?.Trim(),
            Headers = headers,
            SecretHeaderKeys = secretHeaders,
            Instructions = seed.Instructions?.Trim(),
            DisabledTools = disabled,
        };
    }

    private McpPersistedConfig? LoadPersistedConfig()
    {
        try
        {
            if (!File.Exists(_configPath))
            {
                return null;
            }

            var raw = File.ReadAllText(_configPath);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            return JsonSerializer.Deserialize<McpPersistedConfig>(raw, StorageJsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load persisted MCP configuration from {Path}; continuing with defaults.", _configPath);
            return null;
        }
    }

    private async Task PersistConfigAsync(CancellationToken cancellationToken)
    {
        McpPersistedConfig snapshot;
        lock (_stateLock)
        {
            var userServers = _serverOrder
                .Select(id => _servers[id])
                .Where(m => m.Origin == McpServerOrigin.User)
                .Select(m => m.Definition.Clone())
                .ToList();

            var overrides = new Dictionary<string, McpServerOverride>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, ov) in _overrides)
            {
                overrides[key] = new McpServerOverride
                {
                    Enabled = ov.Enabled,
                    CatalogScope = ov.CatalogScope,
                    DisabledTools = ov.DisabledTools is null ? null : new HashSet<string>(ov.DisabledTools, StringComparer.Ordinal),
                    Instructions = ov.Instructions,
                };
            }

            snapshot = new McpPersistedConfig
            {
                Version = 1,
                Servers = userServers,
                Overrides = overrides,
            };
        }

        await _persistLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var dir = Path.GetDirectoryName(_configPath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var json = JsonSerializer.Serialize(snapshot, StorageJsonOptions);
            var tempPath = $"{_configPath}.{Guid.NewGuid():N}.tmp";
            await File.WriteAllTextAsync(tempPath, json, cancellationToken).ConfigureAwait(false);
            File.Move(tempPath, _configPath, overwrite: true);
        }
        finally
        {
            _persistLock.Release();
        }
    }

    private async Task ConnectManagedServerSafeAsync(ManagedServer managed, CancellationToken cancellationToken)
    {
        await managed.ConnectLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            McpServerDefinition def;
            bool enabled;
            lock (_stateLock)
            {
                def = managed.Definition.Clone();
                enabled = GetEffectiveEnabled(managed);
            }

            if (!enabled)
            {
                await DisposeHandleInternalAsync(managed).ConfigureAwait(false);
        _mcpAppResourceCache?.InvalidateServer(managed.Definition.Id);
                lock (_stateLock)
                {
                    managed.Status = McpServerConnectionStatus.Disabled;
                    managed.StatusMessage = "Disabled";
                    managed.Tools = [];
                }

                return;
            }

            if (def.Transport == McpTransportKind.Stdio &&
                managed.Origin != McpServerOrigin.BuiltIn &&
                !_options.Mcp.AllowStdio)
            {
                await DisposeHandleInternalAsync(managed).ConfigureAwait(false);
        _mcpAppResourceCache?.InvalidateServer(managed.Definition.Id);
                lock (_stateLock)
                {
                    managed.Status = McpServerConnectionStatus.Error;
                    managed.StatusMessage = "Local stdio MCP servers are disabled (PLAYGROUND_MCP_ALLOW_STDIO=false).";
                    managed.Tools = [];
                }

                return;
            }

            await DisposeHandleInternalAsync(managed).ConfigureAwait(false);
        _mcpAppResourceCache?.InvalidateServer(managed.Definition.Id);

            lock (_stateLock)
            {
                managed.Status = McpServerConnectionStatus.Connecting;
                managed.StatusMessage = "Connecting...";
            }

            var connectTimeout = TimeSpan.FromSeconds(_options.Mcp.ConnectTimeoutSeconds);
            var toolTimeout = TimeSpan.FromSeconds(_options.Mcp.ToolTimeoutSeconds);
            var handle = await _clientFactory
                .ConnectAsync(def, connectTimeout, toolTimeout, cancellationToken)
                .ConfigureAwait(false);

            lock (_stateLock)
            {
                managed.Handle = handle;
                managed.Tools = handle.Tools;
                managed.Status = McpServerConnectionStatus.Ready;
                managed.LastConnectedAt = DateTimeOffset.UtcNow;
                var warnSuffix = handle.Warnings.Count > 0 ? $" · {string.Join(" ", handle.Warnings)}" : string.Empty;
                managed.StatusMessage = $"Connected ({handle.Tools.Count} {(handle.Tools.Count == 1 ? "tool" : "tools")}){warnSuffix}";
            }

            // Cached ui:// bundles are stale once the server reports that its resource list changed.
            handle.SubscribeResourceListChanged(() => _mcpAppResourceCache?.InvalidateServer(def.Id));

            _logger.LogInformation(
                "Custom MCP server '{Name}' ({Id}, {Transport}) connected with {ToolCount} tools.",
                def.Name,
                def.Id,
                def.Transport,
                handle.Tools.Count);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Host shutdown or explicit cancellation.
        }
        catch (Exception ex)
        {
            lock (_stateLock)
            {
                managed.Status = McpServerConnectionStatus.Error;
                managed.StatusMessage = ex.Message;
                managed.Tools = [];
            }

            _logger.LogWarning(ex, "Failed to connect to MCP server '{Id}'.", managed.Definition.Id);
        }
        finally
        {
            managed.ConnectLock.Release();
        }
    }

    private async Task DisconnectManagedServerAsync(ManagedServer managed)
    {
        await managed.ConnectLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await DisposeHandleInternalAsync(managed).ConfigureAwait(false);
        _mcpAppResourceCache?.InvalidateServer(managed.Definition.Id);
            lock (_stateLock)
            {
                managed.Tools = [];
                if (managed.Status != McpServerConnectionStatus.Disabled)
                {
                    managed.Status = McpServerConnectionStatus.Disconnected;
                    managed.StatusMessage = "Disconnected";
                }
            }
        }
        finally
        {
            managed.ConnectLock.Release();
        }
    }

    private async Task DisposeHandleInternalAsync(ManagedServer managed)
    {
        IMcpClientHandle? handle;
        lock (_stateLock)
        {
            handle = managed.Handle;
            managed.Handle = null;
        }

        if (handle is not null)
        {
            try
            {
                await handle.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Error disposing MCP client handle for '{Id}'.", managed.Definition.Id);
            }
        }
    }

    private async Task ShutdownAsync(CancellationToken cancellationToken)
    {
        var cts = Interlocked.Exchange(ref _hostCts, null);
        if (cts is not null)
        {
            await cts.CancelAsync().ConfigureAwait(false);
        }

        if (_backgroundStartupTask is { } bg)
        {
            try
            {
                await bg.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                // Ignore startup cancellation/failure on shutdown.
            }
        }

        List<ManagedServer> all;
        lock (_stateLock)
        {
            all = [.. _servers.Values];
        }

        foreach (var m in all)
        {
            await DisposeHandleInternalAsync(m).ConfigureAwait(false);
            m.ConnectLock.Dispose();
        }

        cts?.Dispose();
    }

    private McpServerSnapshot GetServerSnapshotOrThrow(string id)
    {
        lock (_stateLock)
        {
            var collisionCounts = ComputeEnabledToolNameCountsLocked();
            if (string.Equals(id, BuiltInGliderId, StringComparison.OrdinalIgnoreCase))
            {
                return BuildGliderSnapshotLocked(collisionCounts);
            }

            if (_servers.TryGetValue(id, out var managed))
            {
                return BuildManagedSnapshotLocked(managed, collisionCounts);
            }
        }

        throw new KeyNotFoundException($"MCP server '{id}' was not found.");
    }

    private Dictionary<string, int> ComputeEnabledToolNameCountsLocked()
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        if (GetGliderEffectiveEnabledLocked() && _analyzerService.Status == CodeAnalyzerConnectionStatus.Ready)
        {
            var gliderDisabled = GetGliderDisabledToolsLocked();
            foreach (var tool in _analyzerService.AnalysisTools)
            {
                if (!gliderDisabled.Contains(tool.Name))
                {
                    counts[tool.Name] = counts.GetValueOrDefault(tool.Name) + 1;
                }
            }
        }

        foreach (var id in _serverOrder)
        {
            if (!_servers.TryGetValue(id, out var managed) ||
                !GetEffectiveEnabled(managed) ||
                managed.Status != McpServerConnectionStatus.Ready)
            {
                continue;
            }

            var disabled = GetEffectiveDisabledTools(managed);
            foreach (var tool in managed.Tools)
            {
                if (!disabled.Contains(tool.Name))
                {
                    counts[tool.Name] = counts.GetValueOrDefault(tool.Name) + 1;
                }
            }
        }

        return counts;
    }

    private McpServerSnapshot BuildGliderSnapshotLocked(Dictionary<string, int> collisionCounts)
    {
        var enabled = GetGliderEffectiveEnabledLocked();
        var scope = GetGliderEffectiveScopeLocked();
        var disabled = GetGliderDisabledToolsLocked();
        var instructions = _overrides.TryGetValue(BuiltInGliderId, out var ov) ? ov.Instructions : null;

        var status = !enabled
            ? McpServerConnectionStatus.Disabled
            : _analyzerService.Status switch
            {
                CodeAnalyzerConnectionStatus.Ready => McpServerConnectionStatus.Ready,
                CodeAnalyzerConnectionStatus.Starting => McpServerConnectionStatus.Connecting,
                CodeAnalyzerConnectionStatus.Disabled => McpServerConnectionStatus.Disabled,
                _ => McpServerConnectionStatus.Error,
            };

        var tools = new List<McpToolInfo>(_analyzerService.AnalysisTools.Count);
        foreach (var fn in _analyzerService.AnalysisTools)
        {
            var isToolEnabled = !disabled.Contains(fn.Name);
            var exposedName = isToolEnabled && collisionCounts.GetValueOrDefault(fn.Name) > 1
                ? $"{BuiltInGliderId}__{fn.Name}"
                : fn.Name;
            tools.Add(new McpToolInfo(
                Name: fn.Name,
                ExposedName: exposedName,
                Title: null,
                Description: fn.Description,
                Enabled: isToolEnabled,
                ReadOnlyHint: true,
                DestructiveHint: false,
                IdempotentHint: true,
                OpenWorldHint: false,
                IsDryRunPreview: GliderMcpService.DryRunPreviewToolNames.Contains(fn.Name)));
        }

        var workspaceSummary = string.IsNullOrWhiteSpace(_analyzerService.ActiveWorkspacePath)
            ? null
            : Path.GetFileName(_analyzerService.ActiveWorkspacePath);

        return new McpServerSnapshot(
            Id: BuiltInGliderId,
            Name: GliderMcpService.ProviderDisplayName,
            Origin: McpServerOrigin.BuiltIn,
            Transport: McpTransportKind.Stdio,
            HttpMode: McpHttpMode.Auto,
            Enabled: enabled,
            CatalogScope: scope,
            Status: status,
            StatusMessage: _analyzerService.Status == CodeAnalyzerConnectionStatus.Disabled
                ? _analyzerService.StatusMessage
                : enabled
                    ? _analyzerService.StatusMessage
                    : "Disabled by user",
            Command: _options.CodeAnalyzer.McpCommand ?? "dotnet tool exec \"glider@*\"",
            Args: [],
            WorkingDirectory: null,
            Env: [],
            Url: null,
            Headers: [],
            Instructions: instructions,
            Tools: tools,
            EnabledToolCount: tools.Count(t => t.Enabled),
            TotalToolCount: tools.Count,
            LastConnectedAt: null,
            WorkspaceSummary: workspaceSummary);
    }

    private McpServerSnapshot BuildManagedSnapshotLocked(
        ManagedServer managed,
        Dictionary<string, int> collisionCounts)
    {
        var def = managed.Definition;
        var enabled = GetEffectiveEnabled(managed);
        var scope = GetEffectiveScope(managed);
        var disabled = GetEffectiveDisabledTools(managed);
        var instructions = GetEffectiveInstructions(managed);

        var tools = new List<McpToolInfo>(managed.Tools.Count);
        foreach (var t in managed.Tools)
        {
            var isToolEnabled = !disabled.Contains(t.Name);
            var exposedName = isToolEnabled && collisionCounts.GetValueOrDefault(t.Name) > 1
                ? $"{def.Id}__{t.Name}"
                : t.Name;

            tools.Add(new McpToolInfo(
                Name: t.Name,
                ExposedName: exposedName,
                Title: t.Title,
                Description: t.Description,
                Enabled: isToolEnabled,
                ReadOnlyHint: t.ReadOnlyHint,
                DestructiveHint: t.DestructiveHint,
                IdempotentHint: t.IdempotentHint,
                OpenWorldHint: t.OpenWorldHint,
                UiResourceUri: t.UiMetadata?.ResourceUri));
        }

        return new McpServerSnapshot(
            Id: def.Id,
            Name: def.Name,
            Origin: managed.Origin,
            Transport: def.Transport,
            HttpMode: def.HttpMode,
            Enabled: enabled,
            CatalogScope: scope,
            Status: enabled ? managed.Status : McpServerConnectionStatus.Disabled,
            StatusMessage: enabled ? managed.StatusMessage : "Disabled",
            Command: def.Command,
            Args: [.. def.Args],
            WorkingDirectory: def.WorkingDirectory,
            Env: McpSecretHelper.ToMaskedEntries(def.Env, def.SecretEnvKeys),
            Url: def.Url,
            Headers: McpSecretHelper.ToMaskedEntries(def.Headers, def.SecretHeaderKeys),
            Instructions: instructions,
            Tools: tools,
            EnabledToolCount: tools.Count(t => t.Enabled),
            TotalToolCount: tools.Count,
            LastConnectedAt: managed.LastConnectedAt);
    }

    private McpServerDefinition BuildDefinitionFromRequest(
        McpServerUpsertRequest request,
        McpServerDefinition? existing,
        string? explicitId)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            name = existing?.Name;
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException("Server name is required.");
        }

        var id = McpSecretHelper.SlugifyId(
            !string.IsNullOrWhiteSpace(explicitId) ? explicitId : name);

        var transport = ParseTransport(request.Transport, existing?.Transport ?? McpTransportKind.Stdio);
        var httpMode = McpJsonImportParser.ParseHttpMode(request.HttpMode ?? existing?.HttpMode.ToString());
        var scope = McpJsonImportParser.ParseCatalogScope(request.CatalogScope, existing?.CatalogScope ?? McpCatalogScope.All);

        var (env, secretEnv) = McpSecretHelper.MergeKeyValues(
            request.Env,
            existing?.Env,
            existing?.SecretEnvKeys,
            StringComparer.Ordinal);

        var (headers, secretHeaders) = McpSecretHelper.MergeKeyValues(
            request.Headers,
            existing?.Headers,
            existing?.SecretHeaderKeys,
            StringComparer.OrdinalIgnoreCase);

        var disabledTools = request.DisabledTools is not null
            ? new HashSet<string>(request.DisabledTools.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()), StringComparer.Ordinal)
            : existing is not null
                ? new HashSet<string>(existing.DisabledTools, StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal);

        return new McpServerDefinition
        {
            Id = id,
            Name = name,
            Transport = transport,
            HttpMode = httpMode,
            Enabled = request.Enabled ?? existing?.Enabled ?? true,
            CatalogScope = scope,
            Command = request.Command is not null ? NullIfBlank(request.Command) : existing?.Command,
            Args = request.Args is not null ? request.Args.Where(a => a is not null).ToList() : existing is not null ? [.. existing.Args] : [],
            WorkingDirectory = request.WorkingDirectory is not null ? NullIfBlank(request.WorkingDirectory) : existing?.WorkingDirectory,
            Env = env,
            SecretEnvKeys = secretEnv,
            Url = request.Url is not null ? NullIfBlank(request.Url) : existing?.Url,
            Headers = headers,
            SecretHeaderKeys = secretHeaders,
            Instructions = request.Instructions is not null ? NullIfBlank(request.Instructions) : existing?.Instructions,
            DisabledTools = disabledTools,
        };
    }

    private void ValidateDefinition(McpServerDefinition def, bool enforceStdioPolicy)
    {
        if (string.IsNullOrWhiteSpace(def.Name))
        {
            throw new InvalidOperationException("Server name is required.");
        }

        if (def.Transport == McpTransportKind.Stdio)
        {
            if (enforceStdioPolicy && !_options.Mcp.AllowStdio)
            {
                throw new InvalidOperationException("Local stdio MCP servers are disabled (PLAYGROUND_MCP_ALLOW_STDIO=false).");
            }

            if (string.IsNullOrWhiteSpace(def.Command))
            {
                throw new InvalidOperationException("A command is required for stdio MCP servers.");
            }
        }
        else if (def.Transport == McpTransportKind.Http)
        {
            if (string.IsNullOrWhiteSpace(def.Url))
            {
                throw new InvalidOperationException("A URL is required for HTTP/SSE MCP servers.");
            }

            var expanded = McpSecretHelper.ExpandEnvironmentVariables(def.Url.Trim());
            if (!expanded.Contains("${", StringComparison.Ordinal) &&
                (!Uri.TryCreate(expanded, UriKind.Absolute, out var uri) ||
                 (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
            {
                throw new InvalidOperationException($"Invalid URL '{def.Url}'. Expected an absolute http:// or https:// URL.");
            }
        }
    }

    private static McpTransportKind ParseTransport(string? raw, McpTransportKind fallback) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "stdio" => McpTransportKind.Stdio,
            "http" or "sse" or "streamablehttp" or "streamable-http" => McpTransportKind.Http,
            _ => fallback,
        };

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void NormalizeDefinitionCollections(McpServerDefinition def)
    {
        def.Args ??= [];
        def.Env = def.Env is null
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : new Dictionary<string, string>(def.Env, StringComparer.Ordinal);
        def.SecretEnvKeys = def.SecretEnvKeys is null
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(def.SecretEnvKeys, StringComparer.OrdinalIgnoreCase);
        def.Headers = def.Headers is null
            ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(def.Headers, StringComparer.OrdinalIgnoreCase);
        def.SecretHeaderKeys = def.SecretHeaderKeys is null
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(def.SecretHeaderKeys, StringComparer.OrdinalIgnoreCase);
        def.DisabledTools = def.DisabledTools is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : new HashSet<string>(def.DisabledTools, StringComparer.Ordinal);
    }

    private bool GetGliderEffectiveEnabledLocked()
    {
        if (_analyzerService.Status == CodeAnalyzerConnectionStatus.Disabled)
        {
            return false;
        }

        if (_overrides.TryGetValue(BuiltInGliderId, out var ov) && ov.Enabled.HasValue)
        {
            return ov.Enabled.Value;
        }

        return true;
    }

    private McpCatalogScope GetGliderEffectiveScopeLocked() =>
        _overrides.TryGetValue(BuiltInGliderId, out var ov) && ov.CatalogScope.HasValue
            ? ov.CatalogScope.Value
            : McpCatalogScope.CodeAnalyzer;

    private IReadOnlySet<string> GetGliderDisabledToolsLocked() =>
        _overrides.TryGetValue(BuiltInGliderId, out var ov) && ov.DisabledTools is not null
            ? ov.DisabledTools
            : (IReadOnlySet<string>)EmptyStringSet;

    private bool GetEffectiveEnabled(ManagedServer managed) =>
        managed.Origin != McpServerOrigin.User &&
        _overrides.TryGetValue(managed.Definition.Id, out var ov) &&
        ov.Enabled.HasValue
            ? ov.Enabled.Value
            : managed.Definition.Enabled;

    private McpCatalogScope GetEffectiveScope(ManagedServer managed) =>
        managed.Origin != McpServerOrigin.User &&
        _overrides.TryGetValue(managed.Definition.Id, out var ov) &&
        ov.CatalogScope.HasValue
            ? ov.CatalogScope.Value
            : managed.Definition.CatalogScope;

    private IReadOnlySet<string> GetEffectiveDisabledTools(ManagedServer managed) =>
        managed.Origin != McpServerOrigin.User &&
        _overrides.TryGetValue(managed.Definition.Id, out var ov) &&
        ov.DisabledTools is not null
            ? ov.DisabledTools
            : managed.Definition.DisabledTools;

    private string? GetEffectiveInstructions(ManagedServer managed) =>
        managed.Origin != McpServerOrigin.User &&
        _overrides.TryGetValue(managed.Definition.Id, out var ov) &&
        ov.Instructions is not null
            ? ov.Instructions
            : managed.Definition.Instructions;

    private static bool ScopeMatchesCatalog(McpCatalogScope scope, string catalogId) =>
        scope switch
        {
            McpCatalogScope.All => true,
            McpCatalogScope.Playground => string.Equals(catalogId, CatalogService.PlaygroundCatalogId, StringComparison.Ordinal),
            McpCatalogScope.CodeAnalyzer => string.Equals(catalogId, CatalogService.CodeAnalyzerCatalogId, StringComparison.Ordinal),
            _ => false,
        };

    private static readonly HashSet<string> EmptyStringSet = new(StringComparer.Ordinal);

    private sealed class ManagedServer(McpServerOrigin origin, McpServerDefinition definition)
    {
        public McpServerOrigin Origin { get; } = origin;
        public McpServerDefinition Definition { get; set; } = definition;
        public SemaphoreSlim ConnectLock { get; } = new(1, 1);
        public IMcpClientHandle? Handle { get; set; }
        public IReadOnlyList<McpDiscoveredTool> Tools { get; set; } = [];
        public McpServerConnectionStatus Status { get; set; } = McpServerConnectionStatus.Disconnected;
        public string? StatusMessage { get; set; }
        public DateTimeOffset? LastConnectedAt { get; set; }
    }

    private sealed class RenamedAIFunction(AIFunction inner, string exposedName) : DelegatingAIFunction(inner)
    {
        public override string Name => exposedName;
    }
}
