using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Surfacekraft.A2ui.Playground.Agent;
using Surfacekraft.A2ui.Playground.Configuration;
using Surfacekraft.A2ui.Playground.Mcp;
using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Playground.Providers;

/// <summary>
/// Unified registry &amp; client router over legacy <c>OPENAI_*</c> environment configuration,
/// <c>appsettings.json</c>-seeded provider profiles (<c>Providers:Profiles</c>), and user-configured
/// providers persisted to <c>playground-providers.json</c>.
/// </summary>
public sealed class ModelProviderRegistryService : IModelProviderRegistry, IDisposable
{
    private static readonly JsonSerializerOptions StorageJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private static readonly TimeSpan TestConnectionTimeout = TimeSpan.FromSeconds(25);

    private readonly PlaygroundOptions _options;
    private readonly ModelProviderClientFactory _clientFactory;
    private readonly ILogger<ModelProviderRegistryService> _logger;
    private readonly string _configPath;

    private readonly Lock _stateLock = new();
    private readonly SemaphoreSlim _persistLock = new(1, 1);

    private readonly Dictionary<string, ManagedProvider> _providers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ModelProviderOverride> _overrides = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _providerOrder = [];
    private readonly Dictionary<string, CachedClient> _clientCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<IChatClient> _retiredClients = [];
    private readonly IChatClient _unconfiguredClient = new UnconfiguredChatClient();

    private string? _seededDefaultProviderId;
    private string? _persistedDefaultProviderId;
    private int _disposed;

    public ModelProviderRegistryService(
        PlaygroundOptions options,
        ModelProviderClientFactory clientFactory,
        ILogger<ModelProviderRegistryService> logger)
    {
        _options = options;
        _clientFactory = clientFactory;
        _logger = logger;
        _configPath = options.Providers.ResolveConfigPath();

        InitializeFromConfig();
    }

    public ModelProviderRegistrySnapshot GetRegistrySnapshot()
    {
        lock (_stateLock)
        {
            var defaultId = ResolveEffectiveDefaultIdLocked();
            var list = new List<ModelProviderSnapshot>(_providerOrder.Count);
            foreach (var id in _providerOrder)
            {
                if (_providers.TryGetValue(id, out var managed))
                {
                    list.Add(BuildSnapshotLocked(managed, defaultId));
                }
            }

            return new ModelProviderRegistrySnapshot(
                ConfigPath: _configPath,
                DefaultProviderId: defaultId,
                Providers: list);
        }
    }

    public ModelCatalogSnapshot GetModelsSnapshot()
    {
        lock (_stateLock)
        {
            if (_providerOrder.Count == 0)
            {
                return new ModelCatalogSnapshot(
                    DefaultModel: "unconfigured",
                    Models:
                    [
                        new ModelChoiceSnapshot(
                            Id: "unconfigured",
                            Label: "Model not configured",
                            Note: "Missing OPENAI_* configuration",
                            Available: false,
                            Reason: "Set OPENAI_ENDPOINT, OPENAI_MODEL, and OPENAI_API_KEY in user secrets or environment variables, or add a provider in Models.",
                            ProviderId: null,
                            Model: null,
                            ApiMode: null,
                            Origin: null,
                            IsDefault: false),
                    ]);
            }

            var defaultId = ResolveEffectiveDefaultIdLocked();
            var list = new List<ModelChoiceSnapshot>(_providerOrder.Count);
            foreach (var id in _providerOrder)
            {
                if (!_providers.TryGetValue(id, out var managed))
                {
                    continue;
                }

                var evaluated = EvaluateLocked(managed);
                var isDefault = string.Equals(managed.Definition.Id, defaultId, StringComparison.OrdinalIgnoreCase);
                var note = !string.IsNullOrWhiteSpace(evaluated.Note)
                    ? evaluated.Note!
                    : evaluated.EndpointDisplay ?? (managed.Origin == ModelProviderOrigin.Env
                        ? "Missing OPENAI_* configuration"
                        : "Endpoint not configured");

                list.Add(new ModelChoiceSnapshot(
                    Id: managed.Definition.Id,
                    Label: managed.Definition.Label,
                    Note: note,
                    Available: evaluated.Available,
                    Reason: evaluated.UnavailableReason,
                    ProviderId: managed.Definition.Id,
                    Model: evaluated.ResolvedModel,
                    ApiMode: evaluated.ApiMode,
                    Origin: managed.Origin,
                    IsDefault: isDefault));
            }

            return new ModelCatalogSnapshot(
                DefaultModel: defaultId ?? list[0].Id,
                Models: list);
        }
    }

    public ModelProviderSnapshot GetProviderSnapshot(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        lock (_stateLock)
        {
            if (!_providers.TryGetValue(id.Trim(), out var managed))
            {
                throw new KeyNotFoundException($"Model provider '{id}' was not found.");
            }

            return BuildSnapshotLocked(managed, ResolveEffectiveDefaultIdLocked());
        }
    }

    public async Task<ModelProviderSnapshot> AddProviderAsync(
        ModelProviderUpsertRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var definition = BuildDefinitionFromRequest(request, existing: null, explicitId: request.Id);
        ValidateDefinitionForSave(definition);

        string id;
        lock (_stateLock)
        {
            if (string.Equals(definition.Id, "unconfigured", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Provider id 'unconfigured' is reserved.");
            }

            if (_providers.ContainsKey(definition.Id))
            {
                throw new InvalidOperationException($"A model provider with id '{definition.Id}' already exists.");
            }

            var managed = new ManagedProvider(ModelProviderOrigin.User, definition);
            _providers[definition.Id] = managed;
            _providerOrder.Add(definition.Id);
            if (request.IsDefault == true)
            {
                _persistedDefaultProviderId = definition.Id;
            }

            id = definition.Id;
        }

        await PersistConfigAsync(cancellationToken).ConfigureAwait(false);
        return GetProviderSnapshot(id);
    }

    public async Task<ModelProviderSnapshot> UpdateProviderAsync(
        string id,
        ModelProviderUpsertRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(request);

        ModelProviderDefinition updated;
        lock (_stateLock)
        {
            if (!_providers.TryGetValue(id.Trim(), out var existing))
            {
                throw new KeyNotFoundException($"Model provider '{id}' was not found.");
            }

            if (existing.Origin != ModelProviderOrigin.User)
            {
                throw new InvalidOperationException(
                    $"Provider '{id}' comes from {existing.Origin} configuration and cannot be edited. You can toggle enablement, change API mode, or set it as default.");
            }

            updated = BuildDefinitionFromRequest(request, existing.Definition, explicitId: existing.Definition.Id);
            ValidateDefinitionForSave(updated);

            existing.Definition = updated;
            if (request.IsDefault == true)
            {
                _persistedDefaultProviderId = existing.Definition.Id;
            }
            else if (request.IsDefault == false &&
                     string.Equals(_persistedDefaultProviderId, existing.Definition.Id, StringComparison.OrdinalIgnoreCase))
            {
                _persistedDefaultProviderId = null;
            }

            InvalidateCachedClientLocked(existing.Definition.Id);
            id = existing.Definition.Id;
        }

        await PersistConfigAsync(cancellationToken).ConfigureAwait(false);
        return GetProviderSnapshot(id);
    }

    public async Task<ModelProviderSnapshot> PatchProviderAsync(
        string id,
        ModelProviderPatchRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(request);

        OpenAiApiMode? parsedApiMode = null;
        if (request.ApiMode is not null)
        {
            if (!PlaygroundOptions.TryParseOpenAiApiMode(request.ApiMode, out var mode))
            {
                throw new InvalidOperationException($"Invalid API mode '{request.ApiMode}'. Expected 'chat' or 'responses'.");
            }

            parsedApiMode = mode;
        }

        string canonicalId;
        lock (_stateLock)
        {
            if (!_providers.TryGetValue(id.Trim(), out var existing))
            {
                throw new KeyNotFoundException($"Model provider '{id}' was not found.");
            }

            canonicalId = existing.Definition.Id;

            if (existing.Origin == ModelProviderOrigin.User)
            {
                if (request.Enabled.HasValue)
                {
                    existing.Definition.Enabled = request.Enabled.Value;
                }

                if (parsedApiMode.HasValue)
                {
                    existing.Definition.ApiMode = parsedApiMode.Value;
                }
            }
            else
            {
                if (!_overrides.TryGetValue(canonicalId, out var ov))
                {
                    ov = new ModelProviderOverride();
                    _overrides[canonicalId] = ov;
                }

                if (request.Enabled.HasValue)
                {
                    ov.Enabled = request.Enabled.Value;
                }

                if (parsedApiMode.HasValue)
                {
                    ov.ApiMode = parsedApiMode.Value;
                }
            }

            if (request.IsDefault == true)
            {
                _persistedDefaultProviderId = canonicalId;
            }
            else if (request.IsDefault == false &&
                     string.Equals(_persistedDefaultProviderId, canonicalId, StringComparison.OrdinalIgnoreCase))
            {
                _persistedDefaultProviderId = null;
            }

            InvalidateCachedClientLocked(canonicalId);
        }

        await PersistConfigAsync(cancellationToken).ConfigureAwait(false);
        return GetProviderSnapshot(canonicalId);
    }

    public async Task<bool> DeleteProviderAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        lock (_stateLock)
        {
            if (!_providers.TryGetValue(id.Trim(), out var existing))
            {
                return false;
            }

            if (existing.Origin != ModelProviderOrigin.User)
            {
                throw new InvalidOperationException(
                    $"Provider '{id}' comes from {existing.Origin} configuration and cannot be deleted. Disable it instead.");
            }

            var canonicalId = existing.Definition.Id;
            _providers.Remove(canonicalId);
            _providerOrder.RemoveAll(x => string.Equals(x, canonicalId, StringComparison.OrdinalIgnoreCase));
            _overrides.Remove(canonicalId);
            if (string.Equals(_persistedDefaultProviderId, canonicalId, StringComparison.OrdinalIgnoreCase))
            {
                _persistedDefaultProviderId = null;
            }

            InvalidateCachedClientLocked(canonicalId);
        }

        await PersistConfigAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task<ModelProviderSnapshot> SetDefaultProviderAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        string canonicalId;
        lock (_stateLock)
        {
            if (!_providers.TryGetValue(id.Trim(), out var existing))
            {
                throw new KeyNotFoundException($"Model provider '{id}' was not found.");
            }

            canonicalId = existing.Definition.Id;
            _persistedDefaultProviderId = canonicalId;
        }

        await PersistConfigAsync(cancellationToken).ConfigureAwait(false);
        return GetProviderSnapshot(canonicalId);
    }

    public async Task<ModelProviderTestResult> TestConnectionAsync(
        ModelProviderUpsertRequest request,
        string? existingProviderId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var sw = Stopwatch.StartNew();
        OpenAiApiMode effectiveMode = OpenAiApiMode.Chat;
        string? effectiveModel = null;
        string? endpointDisplay = null;

        try
        {
            ModelProviderDefinition? existingDef = null;
            ModelProviderOrigin? existingOrigin = null;
            if (!string.IsNullOrWhiteSpace(existingProviderId))
            {
                lock (_stateLock)
                {
                    if (!_providers.TryGetValue(existingProviderId.Trim(), out var existing))
                    {
                        throw new KeyNotFoundException($"Model provider '{existingProviderId}' was not found.");
                    }

                    var evaluatedExisting = EvaluateLocked(existing);
                    existingOrigin = existing.Origin;
                    existingDef = existing.Definition.Clone();
                    existingDef.Enabled = evaluatedExisting.Enabled;
                    existingDef.ApiMode = evaluatedExisting.ApiMode;
                    existingDef.Note = evaluatedExisting.Note;
                }
            }

            var definition = BuildDefinitionForTest(request, existingDef, existingProviderId);
            var evaluated = EvaluateDefinition(
                definition,
                existingOrigin ?? ModelProviderOrigin.User,
                enabled: true,
                apiMode: definition.ApiMode,
                note: definition.Note);

            effectiveMode = evaluated.ApiMode;
            effectiveModel = evaluated.ResolvedModel;
            endpointDisplay = evaluated.EndpointDisplay;

            if (!evaluated.Available ||
                string.IsNullOrWhiteSpace(evaluated.ResolvedEndpoint) ||
                string.IsNullOrWhiteSpace(evaluated.ResolvedModel) ||
                string.IsNullOrWhiteSpace(evaluated.EffectiveApiKey))
            {
                sw.Stop();
                return new ModelProviderTestResult(
                    Ok: false,
                    Error: evaluated.UnavailableReason ?? "Provider configuration is incomplete.",
                    DurationMs: sw.ElapsedMilliseconds,
                    Model: evaluated.ResolvedModel,
                    ApiMode: evaluated.ApiMode,
                    EndpointDisplay: evaluated.EndpointDisplay);
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TestConnectionTimeout);

            var rawClient = _clientFactory.CreateRawChatClient(
                evaluated.ResolvedEndpoint,
                evaluated.ResolvedModel,
                evaluated.EffectiveApiKey,
                evaluated.ApiMode);

            var response = await rawClient
                .GetResponseAsync(
                    [new ChatMessage(ChatRole.User, "Respond with the single word: ok")],
                    new ChatOptions { ModelId = evaluated.ResolvedModel },
                    timeoutCts.Token)
                .ConfigureAwait(false);

            sw.Stop();
            var preview = response.Text?.Trim();
            if (preview is { Length: > 80 })
            {
                preview = preview[..80] + "…";
            }

            return new ModelProviderTestResult(
                Ok: true,
                Error: null,
                DurationMs: sw.ElapsedMilliseconds,
                Model: evaluated.ResolvedModel,
                ApiMode: evaluated.ApiMode,
                EndpointDisplay: evaluated.EndpointDisplay,
                ReplyPreview: preview);
        }
        catch (KeyNotFoundException)
        {
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new ModelProviderTestResult(
                Ok: false,
                Error: ex.Message,
                DurationMs: sw.ElapsedMilliseconds,
                Model: effectiveModel,
                ApiMode: effectiveMode,
                EndpointDisplay: endpointDisplay);
        }
    }

    public IChatClient ResolveChatClient(string? requestedProviderId, out ModelProviderSnapshot? resolvedProvider)
    {
        ManagedProvider target;
        EvaluatedProvider evaluated;
        string? defaultId;

        lock (_stateLock)
        {
            if (_providerOrder.Count == 0)
            {
                resolvedProvider = null;
                return _unconfiguredClient;
            }

            defaultId = ResolveEffectiveDefaultIdLocked();
            target = ResolveProviderLocked(requestedProviderId, defaultId);
            evaluated = EvaluateLocked(target);
            resolvedProvider = BuildSnapshotFromEvaluated(target, evaluated, defaultId);

            if (!evaluated.Available ||
                string.IsNullOrWhiteSpace(evaluated.ResolvedEndpoint) ||
                string.IsNullOrWhiteSpace(evaluated.ResolvedModel) ||
                string.IsNullOrWhiteSpace(evaluated.EffectiveApiKey))
            {
                return _unconfiguredClient;
            }

            var fingerprint = BuildClientFingerprint(
                evaluated.ResolvedEndpoint,
                evaluated.ResolvedModel,
                evaluated.EffectiveApiKey,
                evaluated.ApiMode);

            if (_clientCache.TryGetValue(target.Definition.Id, out var cached) &&
                string.Equals(cached.Fingerprint, fingerprint, StringComparison.Ordinal))
            {
                return cached.Client;
            }

            var created = _clientFactory.CreatePipelineChatClient(
                evaluated.ResolvedEndpoint,
                evaluated.ResolvedModel,
                evaluated.EffectiveApiKey,
                evaluated.ApiMode);

            if (cached is not null)
            {
                _retiredClients.Add(cached.Client);
            }

            _clientCache[target.Definition.Id] = new CachedClient(fingerprint, created);
            return created;
        }
    }

    public string ResolveEffectiveModelLabel(string? requestedProviderId)
    {
        lock (_stateLock)
        {
            if (_providerOrder.Count == 0)
            {
                return "unconfigured";
            }

            var defaultId = ResolveEffectiveDefaultIdLocked();
            ManagedProvider? target = null;
            if (!string.IsNullOrWhiteSpace(requestedProviderId) &&
                !string.Equals(requestedProviderId.Trim(), "unconfigured", StringComparison.OrdinalIgnoreCase))
            {
                target = FindProviderByIdOrModelLocked(requestedProviderId.Trim());
            }

            if (target is null && defaultId is not null)
            {
                _providers.TryGetValue(defaultId, out target);
            }

            if (target is null)
            {
                return _options.EffectiveModelName;
            }

            var evaluated = EvaluateLocked(target);
            return !string.IsNullOrWhiteSpace(evaluated.ResolvedModel)
                ? evaluated.ResolvedModel!
                : target.Definition.Label;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        List<IChatClient> toDispose;
        lock (_stateLock)
        {
            toDispose = [.. _clientCache.Values.Select(c => c.Client), .. _retiredClients];
            _clientCache.Clear();
            _retiredClients.Clear();
        }

        foreach (var client in toDispose)
        {
            try
            {
                client.Dispose();
            }
            catch
            {
                // Ignore client disposal errors during host shutdown.
            }
        }

        _unconfiguredClient.Dispose();
        _persistLock.Dispose();
    }

    private ManagedProvider ResolveProviderLocked(string? requestedProviderId, string? defaultId)
    {
        if (!string.IsNullOrWhiteSpace(requestedProviderId) &&
            !string.Equals(requestedProviderId.Trim(), "unconfigured", StringComparison.OrdinalIgnoreCase))
        {
            var matched = FindProviderByIdOrModelLocked(requestedProviderId.Trim());
            if (matched is not null)
            {
                return matched;
            }

            throw new InvalidOperationException($"Model provider '{requestedProviderId.Trim()}' is not configured.");
        }

        if (defaultId is not null && _providers.TryGetValue(defaultId, out var defProvider))
        {
            return defProvider;
        }

        return _providers[_providerOrder[0]];
    }

    private ManagedProvider? FindProviderByIdOrModelLocked(string key)
    {
        if (_providers.TryGetValue(key, out var exact))
        {
            return exact;
        }

        ManagedProvider? unavailableMatch = null;
        foreach (var id in _providerOrder)
        {
            var candidate = _providers[id];
            var evaluated = EvaluateLocked(candidate);
            if (!string.Equals(evaluated.ResolvedModel, key, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (evaluated.Available)
            {
                return candidate;
            }

            unavailableMatch ??= candidate;
        }

        return unavailableMatch;
    }

    private string? ResolveEffectiveDefaultIdLocked()
    {
        if (_providerOrder.Count == 0)
        {
            return null;
        }

        string? TryAvailableCandidate(string? id)
        {
            if (string.IsNullOrWhiteSpace(id) || !_providers.TryGetValue(id.Trim(), out var candidate))
            {
                return null;
            }

            return EvaluateLocked(candidate).Available ? candidate.Definition.Id : null;
        }

        if (TryAvailableCandidate(_persistedDefaultProviderId) is { } persistedAvailable)
        {
            return persistedAvailable;
        }

        if (TryAvailableCandidate(_options.Providers.DefaultProviderId) is { } configuredAvailable)
        {
            return configuredAvailable;
        }

        if (TryAvailableCandidate(_seededDefaultProviderId) is { } seededAvailable)
        {
            return seededAvailable;
        }

        foreach (var id in _providerOrder)
        {
            var candidate = _providers[id];
            if (EvaluateLocked(candidate).Available)
            {
                return candidate.Definition.Id;
            }
        }

        if (!string.IsNullOrWhiteSpace(_persistedDefaultProviderId) &&
            _providers.TryGetValue(_persistedDefaultProviderId.Trim(), out var persistedExisting))
        {
            return persistedExisting.Definition.Id;
        }

        if (!string.IsNullOrWhiteSpace(_options.Providers.DefaultProviderId) &&
            _providers.TryGetValue(_options.Providers.DefaultProviderId.Trim(), out var configuredExisting))
        {
            return configuredExisting.Definition.Id;
        }

        if (!string.IsNullOrWhiteSpace(_seededDefaultProviderId) &&
            _providers.TryGetValue(_seededDefaultProviderId.Trim(), out var seededExisting))
        {
            return seededExisting.Definition.Id;
        }

        return _providerOrder[0];
    }

    private void InitializeFromConfig()
    {
        lock (_stateLock)
        {
            // 1. Legacy single-model OPENAI_* slot if any env field is populated
            if (!string.IsNullOrWhiteSpace(_options.OpenAiEndpoint) ||
                !string.IsNullOrWhiteSpace(_options.OpenAiModel) ||
                !string.IsNullOrWhiteSpace(_options.OpenAiApiKey))
            {
                var envId = !string.IsNullOrWhiteSpace(_options.OpenAiModel)
                    ? _options.OpenAiModel.Trim()
                    : "env-default";
                var envDef = new ModelProviderDefinition
                {
                    Id = envId,
                    Label = _options.EffectiveModelName,
                    Endpoint = _options.OpenAiEndpoint?.Trim(),
                    Model = _options.OpenAiModel?.Trim(),
                    ApiKey = _options.OpenAiApiKey?.Trim(),
                    ApiMode = _options.OpenAiApiMode,
                    Enabled = true,
                };
                _providers[envDef.Id] = new ManagedProvider(ModelProviderOrigin.Env, envDef);
                _providerOrder.Add(envDef.Id);
            }

            // 2. Seeded profiles from appsettings / IConfiguration ("Providers:Profiles")
            foreach (var seed in _options.Providers.Profiles)
            {
                var def = ConvertSeededProvider(seed);
                if (def is null)
                {
                    continue;
                }

                def.Id = EnsureUniqueIdLocked(def.Id);
                _providers[def.Id] = new ManagedProvider(ModelProviderOrigin.Seeded, def);
                _providerOrder.Add(def.Id);

                if (seed.IsDefault && _seededDefaultProviderId is null)
                {
                    _seededDefaultProviderId = def.Id;
                }
            }

            // 3. Persisted user providers & overrides from playground-providers.json
            var persisted = LoadPersistedConfig();
            if (persisted is not null)
            {
                if (!string.IsNullOrWhiteSpace(persisted.DefaultProviderId))
                {
                    _persistedDefaultProviderId = persisted.DefaultProviderId.Trim();
                }

                foreach (var (key, ov) in persisted.Overrides)
                {
                    if (!string.IsNullOrWhiteSpace(key) && ov is not null)
                    {
                        _overrides[key.Trim()] = ov;
                    }
                }

                foreach (var def in persisted.Providers)
                {
                    if (def is null || (string.IsNullOrWhiteSpace(def.Label) && string.IsNullOrWhiteSpace(def.Model)))
                    {
                        continue;
                    }

                    var rawId = !string.IsNullOrWhiteSpace(def.Id)
                        ? def.Id
                        : McpSecretHelper.SlugifyId(string.IsNullOrWhiteSpace(def.Label) ? def.Model : def.Label, "provider");
                    def.Id = EnsureUniqueIdLocked(McpSecretHelper.SlugifyId(rawId, "provider"));
                    def.Label = string.IsNullOrWhiteSpace(def.Label) ? (def.Model?.Trim() ?? def.Id) : def.Label.Trim();
                    def.Endpoint = NullIfBlank(def.Endpoint);
                    def.Model = NullIfBlank(def.Model);
                    def.ApiKey = string.IsNullOrWhiteSpace(def.ApiKey) ? null : def.ApiKey.Trim();
                    def.Note = NullIfBlank(def.Note);

                    _providers[def.Id] = new ManagedProvider(ModelProviderOrigin.User, def);
                    _providerOrder.Add(def.Id);
                }
            }
        }
    }

    private ModelProviderDefinition? ConvertSeededProvider(SeededModelProviderOptions seed)
    {
        var label = NullIfBlank(seed.Label) ?? NullIfBlank(seed.Name) ?? NullIfBlank(seed.Model);
        var rawId = NullIfBlank(seed.Id);
        if (label is null && rawId is null)
        {
            return null;
        }

        var id = !string.IsNullOrWhiteSpace(rawId)
            ? McpSecretHelper.SlugifyId(rawId, "provider")
            : McpSecretHelper.SlugifyId(label, "provider");

        if (!PlaygroundOptions.TryParseOpenAiApiMode(seed.ApiMode, out var apiMode))
        {
            _logger.LogWarning(
                "Invalid ApiMode '{ApiMode}' on seeded model provider '{ProviderId}'; defaulting to 'chat'.",
                seed.ApiMode,
                id);
            apiMode = OpenAiApiMode.Chat;
        }

        return new ModelProviderDefinition
        {
            Id = id,
            Label = label ?? id,
            Endpoint = NullIfBlank(seed.Endpoint),
            Model = NullIfBlank(seed.Model),
            ApiKey = string.IsNullOrWhiteSpace(seed.ApiKey) ? null : seed.ApiKey.Trim(),
            ApiMode = apiMode,
            Note = NullIfBlank(seed.Note),
            Enabled = seed.Enabled,
        };
    }

    private string EnsureUniqueIdLocked(string baseId)
    {
        if (!string.Equals(baseId, "unconfigured", StringComparison.OrdinalIgnoreCase) &&
            !_providers.ContainsKey(baseId))
        {
            return baseId;
        }

        var suffix = 2;
        while (true)
        {
            var candidate = $"{baseId}-{suffix}";
            if (!_providers.ContainsKey(candidate))
            {
                return candidate;
            }

            suffix++;
        }
    }

    private ModelProviderPersistedConfig? LoadPersistedConfig()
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

            return JsonSerializer.Deserialize<ModelProviderPersistedConfig>(raw, StorageJsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load persisted model providers from {Path}; continuing with defaults.", _configPath);
            return null;
        }
    }

    private async Task PersistConfigAsync(CancellationToken cancellationToken)
    {
        ModelProviderPersistedConfig snapshot;
        lock (_stateLock)
        {
            var userProviders = _providerOrder
                .Select(id => _providers[id])
                .Where(m => m.Origin == ModelProviderOrigin.User)
                .Select(m => m.Definition.Clone())
                .ToList();

            var overrides = new Dictionary<string, ModelProviderOverride>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, ov) in _overrides)
            {
                overrides[key] = new ModelProviderOverride
                {
                    Enabled = ov.Enabled,
                    ApiMode = ov.ApiMode,
                    Note = ov.Note,
                };
            }

            snapshot = new ModelProviderPersistedConfig
            {
                Version = 1,
                DefaultProviderId = _persistedDefaultProviderId,
                Providers = userProviders,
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

    private void InvalidateCachedClientLocked(string providerId)
    {
        if (_clientCache.Remove(providerId, out var cached))
        {
            _retiredClients.Add(cached.Client);
        }
    }

    private ModelProviderSnapshot BuildSnapshotLocked(ManagedProvider managed, string? defaultId)
    {
        var evaluated = EvaluateLocked(managed);
        return BuildSnapshotFromEvaluated(managed, evaluated, defaultId);
    }

    private static ModelProviderSnapshot BuildSnapshotFromEvaluated(
        ManagedProvider managed,
        EvaluatedProvider evaluated,
        string? defaultId)
    {
        var hasApiKey = !string.IsNullOrWhiteSpace(managed.Definition.ApiKey);
        return new ModelProviderSnapshot(
            Id: managed.Definition.Id,
            Label: managed.Definition.Label,
            Origin: managed.Origin,
            Endpoint: managed.Definition.Endpoint,
            EndpointDisplay: evaluated.EndpointDisplay,
            Model: managed.Definition.Model,
            ApiKey: hasApiKey ? McpSecretHelper.MaskValue : null,
            HasApiKey: hasApiKey,
            ApiMode: evaluated.ApiMode,
            Note: evaluated.Note,
            Enabled: evaluated.Enabled,
            IsDefault: string.Equals(managed.Definition.Id, defaultId, StringComparison.OrdinalIgnoreCase),
            Available: evaluated.Available,
            UnavailableReason: evaluated.UnavailableReason);
    }

    private EvaluatedProvider EvaluateLocked(ManagedProvider managed)
    {
        var def = managed.Definition;
        ModelProviderOverride? ov = null;
        if (managed.Origin != ModelProviderOrigin.User)
        {
            _overrides.TryGetValue(def.Id, out ov);
        }

        var enabled = ov?.Enabled ?? def.Enabled;
        var apiMode = ov?.ApiMode ?? def.ApiMode;
        var note = ov?.Note ?? def.Note;
        return EvaluateDefinition(def, managed.Origin, enabled, apiMode, note);
    }

    private static EvaluatedProvider EvaluateDefinition(
        ModelProviderDefinition def,
        ModelProviderOrigin origin,
        bool enabled,
        OpenAiApiMode apiMode,
        string? note)
    {
        var unresolvedVars = new HashSet<string>(StringComparer.Ordinal);
        var expandedEndpoint = string.IsNullOrWhiteSpace(def.Endpoint)
            ? null
            : ModelProviderClientFactory.NormalizeBaseEndpoint(
                McpSecretHelper.ExpandEnvironmentVariables(def.Endpoint.Trim(), unresolvedVars));
        var expandedModel = string.IsNullOrWhiteSpace(def.Model)
            ? null
            : McpSecretHelper.ExpandEnvironmentVariables(def.Model.Trim(), unresolvedVars).Trim();
        var expandedApiKey = string.IsNullOrWhiteSpace(def.ApiKey)
            ? null
            : McpSecretHelper.ExpandEnvironmentVariables(def.ApiKey.Trim(), unresolvedVars).Trim();

        Uri? uri = null;
        string? endpointDisplay = null;
        var validEndpoint = !string.IsNullOrWhiteSpace(expandedEndpoint) &&
            !expandedEndpoint.Contains("${", StringComparison.Ordinal) &&
            Uri.TryCreate(expandedEndpoint, UriKind.Absolute, out uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
            !string.IsNullOrWhiteSpace(uri.Host);

        if (validEndpoint && uri is not null)
        {
            endpointDisplay = uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}";
        }

        string? unavailableReason = null;
        if (!enabled)
        {
            unavailableReason = "Disabled in model providers.";
        }
        else if (unresolvedVars.Count > 0)
        {
            unavailableReason = $"Missing environment variable(s): {string.Join(", ", unresolvedVars.OrderBy(v => v, StringComparer.Ordinal))}";
        }
        else if (string.IsNullOrWhiteSpace(expandedEndpoint))
        {
            unavailableReason = origin == ModelProviderOrigin.Env
                ? "Missing OPENAI_ENDPOINT environment variable."
                : "Endpoint URL is required.";
        }
        else if (!validEndpoint)
        {
            unavailableReason = $"Invalid endpoint URL '{expandedEndpoint}'. Expected an http:// or https:// URL.";
        }
        else if (string.IsNullOrWhiteSpace(expandedModel))
        {
            unavailableReason = origin == ModelProviderOrigin.Env
                ? "Missing OPENAI_MODEL environment variable."
                : "Model identifier is required.";
        }
        else if (string.IsNullOrWhiteSpace(expandedApiKey))
        {
            if (origin == ModelProviderOrigin.Env)
            {
                unavailableReason = "Missing OPENAI_API_KEY environment variable.";
            }
            else if (uri is null || !uri.IsLoopback)
            {
                unavailableReason = "API key is required for non-local endpoints (or use ${ENV_VAR}).";
            }
        }

        var effectiveApiKey = !string.IsNullOrWhiteSpace(expandedApiKey)
            ? expandedApiKey
            : (validEndpoint && uri is { IsLoopback: true } ? "local" : null);

        return new EvaluatedProvider(
            Enabled: enabled,
            ApiMode: apiMode,
            Note: note,
            ResolvedEndpoint: expandedEndpoint,
            ResolvedModel: expandedModel,
            EffectiveApiKey: effectiveApiKey,
            EndpointDisplay: endpointDisplay,
            Available: unavailableReason is null,
            UnavailableReason: unavailableReason);
    }

    private ModelProviderDefinition BuildDefinitionFromRequest(
        ModelProviderUpsertRequest request,
        ModelProviderDefinition? existing,
        string? explicitId)
    {
        var label = NullIfBlank(request.Label) ?? existing?.Label ?? NullIfBlank(request.Model);
        if (string.IsNullOrWhiteSpace(label))
        {
            throw new InvalidOperationException("Provider label is required.");
        }

        var id = !string.IsNullOrWhiteSpace(explicitId)
            ? McpSecretHelper.SlugifyId(explicitId, "provider")
            : McpSecretHelper.SlugifyId(label, "provider");

        OpenAiApiMode apiMode;
        if (request.ApiMode is not null)
        {
            if (!PlaygroundOptions.TryParseOpenAiApiMode(request.ApiMode, out apiMode))
            {
                throw new InvalidOperationException($"Invalid API mode '{request.ApiMode}'. Expected 'chat' or 'responses'.");
            }
        }
        else
        {
            apiMode = existing?.ApiMode ?? OpenAiApiMode.Chat;
        }

        var rawEndpoint = request.Endpoint is not null ? NullIfBlank(request.Endpoint) : existing?.Endpoint;
        var endpoint = rawEndpoint is not null ? ModelProviderClientFactory.NormalizeBaseEndpoint(rawEndpoint) : null;
        var model = request.Model is not null ? NullIfBlank(request.Model) : existing?.Model;
        var note = request.Note is not null ? NullIfBlank(request.Note) : existing?.Note;
        var apiKey = ResolveApiKeyFromRequest(request, existing);

        return new ModelProviderDefinition
        {
            Id = id,
            Label = label,
            Endpoint = endpoint,
            Model = model,
            ApiKey = apiKey,
            ApiMode = apiMode,
            Note = note,
            Enabled = request.Enabled ?? existing?.Enabled ?? true,
        };
    }

    private ModelProviderDefinition BuildDefinitionForTest(
        ModelProviderUpsertRequest request,
        ModelProviderDefinition? existing,
        string? existingProviderId)
    {
        var label = NullIfBlank(request.Label) ?? existing?.Label ?? NullIfBlank(request.Model) ?? "test";
        var id = !string.IsNullOrWhiteSpace(existingProviderId)
            ? existingProviderId.Trim()
            : McpSecretHelper.SlugifyId(request.Id ?? label, "test");

        var apiMode = existing?.ApiMode ?? OpenAiApiMode.Chat;
        if (request.ApiMode is not null)
        {
            if (!PlaygroundOptions.TryParseOpenAiApiMode(request.ApiMode, out apiMode))
            {
                throw new InvalidOperationException($"Invalid API mode '{request.ApiMode}'. Expected 'chat' or 'responses'.");
            }
        }

        var endpoint = request.Endpoint is not null ? NullIfBlank(request.Endpoint) : existing?.Endpoint;
        var model = request.Model is not null ? NullIfBlank(request.Model) : existing?.Model;
        var note = request.Note is not null ? NullIfBlank(request.Note) : existing?.Note;
        var apiKey = ResolveApiKeyFromRequest(request, existing);

        return new ModelProviderDefinition
        {
            Id = id,
            Label = label,
            Endpoint = endpoint,
            Model = model,
            ApiKey = apiKey,
            ApiMode = apiMode,
            Note = note,
            Enabled = request.Enabled ?? existing?.Enabled ?? true,
        };
    }

    private static string? ResolveApiKeyFromRequest(ModelProviderUpsertRequest request, ModelProviderDefinition? existing)
    {
        var keepExisting = request.KeepExistingApiKey ||
            (existing is not null && string.Equals(request.ApiKey?.Trim(), McpSecretHelper.MaskValue, StringComparison.Ordinal));
        if (keepExisting)
        {
            return existing?.ApiKey;
        }

        return request.ApiKey is not null
            ? NullIfBlank(request.ApiKey)
            : existing?.ApiKey;
    }

    private static void ValidateDefinitionForSave(ModelProviderDefinition def)
    {
        if (string.IsNullOrWhiteSpace(def.Label))
        {
            throw new InvalidOperationException("Provider label is required.");
        }

        if (string.IsNullOrWhiteSpace(def.Endpoint))
        {
            throw new InvalidOperationException("Endpoint URL is required.");
        }

        var expandedEndpoint = McpSecretHelper.ExpandEnvironmentVariables(def.Endpoint.Trim());
        if (!expandedEndpoint.Contains("${", StringComparison.Ordinal) &&
            (!Uri.TryCreate(expandedEndpoint, UriKind.Absolute, out var uri) ||
             (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
             string.IsNullOrWhiteSpace(uri.Host)))
        {
            throw new InvalidOperationException($"Invalid endpoint URL '{def.Endpoint}'. Expected an http:// or https:// URL.");
        }

        if (string.IsNullOrWhiteSpace(def.Model))
        {
            throw new InvalidOperationException("Model identifier is required.");
        }
    }

    private static string BuildClientFingerprint(string endpoint, string model, string apiKey, OpenAiApiMode apiMode) =>
        $"{apiMode}|{endpoint}|{model}|{apiKey}";

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed class ManagedProvider(ModelProviderOrigin origin, ModelProviderDefinition definition)
    {
        public ModelProviderOrigin Origin { get; } = origin;
        public ModelProviderDefinition Definition { get; set; } = definition;
    }

    private sealed record CachedClient(string Fingerprint, IChatClient Client);

    private sealed record EvaluatedProvider(
        bool Enabled,
        OpenAiApiMode ApiMode,
        string? Note,
        string? ResolvedEndpoint,
        string? ResolvedModel,
        string? EffectiveApiKey,
        string? EndpointDisplay,
        bool Available,
        string? UnavailableReason);
}
