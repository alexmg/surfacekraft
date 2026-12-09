using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Utils;

/// <summary>
/// Tracks renderer state across turns so agents can validate incremental updates against active surfaces.
/// </summary>
public class RendererState
{
    private static readonly IReadOnlyList<string> V08Actions =
        ["beginRendering", "surfaceUpdate", "dataModelUpdate", "deleteSurface"];

    private static readonly IReadOnlyList<string> V09Actions =
        ["createSurface", "updateComponents", "updateDataModel", "deleteSurface"];

    private static readonly IReadOnlyList<string> V10Actions =
        ["createSurface", "updateComponents", "updateDataModel", "deleteSurface", "callRendererFunction"];

    private static readonly ValidationConfig InProgressValidationConfig = new(
        allowDanglingReferences: true,
        allowMissingRoot: true,
        allowOrphanComponents: true);

    private readonly IReadOnlyList<A2uiCatalog> _catalogs;
    private readonly Dictionary<string, A2uiCatalog> _catalogMap;
    private readonly A2uiVersion _protocolVersion;
    private readonly IReadOnlySet<string> _compatibleVersions;
    private readonly Dictionary<string, SurfaceState> _surfaces = new(StringComparer.Ordinal);
    private readonly HashSet<string> _checkedSurfaceIds = new(StringComparer.Ordinal);
    private readonly HashSet<string> _assumedSurfaces = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<JsonObject>> _pending = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, (int Position, ComponentModel Component)?>> _baseline = new(StringComparer.Ordinal);
    private readonly bool _assumesUnknownSurfaces;
    private readonly IReadOnlyDictionary<string, string>? _surfaceCatalogIds;

    /// <summary>Initializes a new <see cref="RendererState"/> tracking surfaces validated against <paramref name="catalogs"/>.</summary>
    public RendererState(IReadOnlyList<A2uiCatalog> catalogs)
        : this(catalogs, assumesUnknownSurfaces: false, surfaceCatalogIds: null)
    {
    }

    /// <summary>Initializes a <see cref="RendererState"/> with optional unknown-surface assumptions for stateless payload validation.</summary>
    protected RendererState(
        IReadOnlyList<A2uiCatalog> catalogs,
        bool assumesUnknownSurfaces,
        IReadOnlyDictionary<string, string>? surfaceCatalogIds)
    {
        if (catalogs is null || catalogs.Count == 0)
        {
            throw new A2uiCatalogError("At least one active catalog is required to validate A2UI payloads.");
        }

        var versions = new HashSet<A2uiVersion>();
        var catalogMap = new Dictionary<string, A2uiCatalog>(StringComparer.Ordinal);
        foreach (var cat in catalogs)
        {
            versions.Add(cat.Version);
            catalogMap[cat.CatalogId] = cat;
        }

        IReadOnlySet<string> compatible;
        if (versions.All(v => v == A2uiVersion.V08))
        {
            compatible = new HashSet<string>(StringComparer.Ordinal) { "v0.8" };
        }
        else if (versions.All(v => v is A2uiVersion.V09 or A2uiVersion.V091))
        {
            compatible = new HashSet<string>(StringComparer.Ordinal) { "v0.9", "v0.9.1" };
        }
        else if (versions.All(v => v == A2uiVersion.V10))
        {
            compatible = new HashSet<string>(StringComparer.Ordinal) { "1.0" };
        }
        else
        {
            var found = string.Join(", ", versions.Select(v => v.Value()).OrderBy(x => x, StringComparer.Ordinal));
            throw new A2uiCatalogError($"Active catalogs must target compatible protocol versions, got: {found}.");
        }

        _catalogs = catalogs.ToList();
        _catalogMap = catalogMap;
        _protocolVersion = _catalogs[0].Version;
        _compatibleVersions = compatible;
        _assumesUnknownSurfaces = assumesUnknownSurfaces;
        _surfaceCatalogIds = surfaceCatalogIds;
    }

    /// <summary>Gets the active catalogs bound to this renderer state.</summary>
    public IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;
    /// <summary>Gets the identifiers of all currently tracked surfaces.</summary>
    public IReadOnlyList<string> SurfaceIds => _surfaces.Keys.ToList();
    /// <summary>Gets the map of active surface states keyed by surface ID.</summary>
    public IReadOnlyDictionary<string, SurfaceState> Surfaces => _surfaces;
    /// <summary>Gets the shared protocol version targeted by the registered catalogs.</summary>
    public A2uiVersion ProtocolVersion => _protocolVersion;

    /// <summary>Gets the <see cref="SurfaceState"/> for <paramref name="surfaceId"/>, or <c>null</c> if it does not exist.</summary>
    public SurfaceState? GetSurface(string surfaceId) =>
        _surfaces.TryGetValue(surfaceId, out var surface) ? surface : null;

    /// <summary>Validates a standalone A2UI payload against <paramref name="catalogs"/> using an isolated validation state.</summary>
    public static void ValidatePayload(
        IReadOnlyList<A2uiCatalog> catalogs,
        JsonNode? payload,
        IReadOnlyDictionary<string, string>? surfaceCatalogIds = null,
        ValidationConfig? config = null)
    {
        var state = new PayloadValidationState(catalogs, surfaceCatalogIds);
        state.Apply(payload, config);
    }

    /// <summary>Validates a sequence of A2UI messages against <paramref name="catalogs"/> using an isolated validation state.</summary>
    public static void ValidatePayload(
        IEnumerable<JsonObject> messages,
        IReadOnlyList<A2uiCatalog> catalogs,
        IReadOnlyDictionary<string, string>? surfaceCatalogIds = null,
        ValidationConfig? config = null) =>
        ValidatePayload(catalogs, messages, surfaceCatalogIds, config);

    /// <summary>Validates a sequence of A2UI messages against <paramref name="catalogs"/> using an isolated validation state.</summary>
    public static void ValidatePayload(
        IReadOnlyList<A2uiCatalog> catalogs,
        IEnumerable<JsonObject> messages,
        IReadOnlyDictionary<string, string>? surfaceCatalogIds = null,
        ValidationConfig? config = null)
    {
        var arr = new JsonArray();
        foreach (var m in messages)
            arr.Add(m.DeepClone());
        ValidatePayload(catalogs, arr, surfaceCatalogIds, config);
    }

    /// <summary>Captures a deep-cloned snapshot of all surfaces, pending messages, and baseline tracking state.</summary>
    public RendererStateSnapshot CaptureSnapshot()
    {
        var surfaces = new Dictionary<string, SurfaceSnapshot>(StringComparer.Ordinal);
        foreach (var (id, surface) in _surfaces)
        {
            surfaces[id] = surface.CaptureSnapshot();
        }

        var pending = new Dictionary<string, IReadOnlyList<JsonObject>>(StringComparer.Ordinal);
        foreach (var (id, msgs) in _pending)
        {
            pending[id] = msgs.Select(m => (JsonObject)m.DeepClone()).ToList();
        }

        var baseline = new Dictionary<string, Dictionary<string, (int Position, ComponentModel Component)?>>(StringComparer.Ordinal);
        foreach (var (sid, entries) in _baseline)
        {
            var copy = new Dictionary<string, (int Position, ComponentModel Component)?>(StringComparer.Ordinal);
            foreach (var (cid, entry) in entries)
            {
                copy[cid] = entry is { } e
                    ? (e.Position, new ComponentModel(
                        e.Component.Id,
                        e.Component.Type,
                        e.Component.Catalog,
                        (JsonObject)e.Component.InternalProperties.DeepClone(),
                        Uax31.CloneMetadata(e.Component.InternalMetadata)))
                    : null;
            }
            baseline[sid] = copy;
        }

        return new RendererStateSnapshot(
            surfaces,
            new HashSet<string>(_checkedSurfaceIds, StringComparer.Ordinal),
            new HashSet<string>(_assumedSurfaces, StringComparer.Ordinal),
            pending,
            baseline);
    }

    /// <summary>Alias for <see cref="CaptureSnapshot"/> that returns a point-in-time state snapshot.</summary>
    public RendererStateSnapshot SaveSnapshot() => CaptureSnapshot();

    /// <summary>Restores the renderer state from a previously captured <paramref name="snapshot"/>.</summary>
    public void RestoreSnapshot(RendererStateSnapshot snapshot)
    {
        _surfaces.Clear();
        foreach (var (id, surfSnap) in snapshot.Surfaces)
        {
            var surf = new SurfaceState(
                surfSnap.Id,
                surfSnap.DefaultCatalog,
                surfSnap.AvailableCatalogs,
                surfSnap.RootId,
                surfSnap.SendDataModel,
                surfSnap.Theme,
                surfSnap.Metadata,
                surfSnap.ProtocolVersion);
            surf.RestoreSnapshot(surfSnap);
            _surfaces[id] = surf;
        }

        _checkedSurfaceIds.Clear();
        foreach (var id in snapshot.CheckedSurfaceIds)
        {
            _checkedSurfaceIds.Add(id);
        }

        _assumedSurfaces.Clear();
        foreach (var id in snapshot.AssumedSurfaces)
        {
            _assumedSurfaces.Add(id);
        }

        _pending.Clear();
        if (snapshot.PendingMessages is not null)
        {
            foreach (var (id, msgs) in snapshot.PendingMessages)
            {
                _pending[id] = msgs.Select(m => (JsonObject)m.DeepClone()).ToList();
            }
        }

        _baseline.Clear();
        if (snapshot.BaselineComponents is { } snapBaseline)
        {
            foreach (var (sid, entries) in snapBaseline)
            {
                var copy = new Dictionary<string, (int Position, ComponentModel Component)?>(StringComparer.Ordinal);
                foreach (var (cid, entry) in entries)
                {
                    copy[cid] = entry is { } e
                        ? (e.Position, new ComponentModel(
                            e.Component.Id,
                            e.Component.Type,
                            e.Component.Catalog,
                            (JsonObject)e.Component.InternalProperties.DeepClone(),
                            Uax31.CloneMetadata(e.Component.InternalMetadata)))
                        : null;
                }
                _baseline[sid] = copy;
            }
        }
    }

    /// <summary>Executes <paramref name="action"/> atomically, rolling back state if an exception is thrown.</summary>
    public void InTransaction(Action action)
    {
        var snapshot = CaptureSnapshot();
        try
        {
            action();
        }
        catch
        {
            RestoreSnapshot(snapshot);
            throw;
        }
    }

    /// <summary>Alias for <see cref="InTransaction(Action)"/> that executes <paramref name="action"/> atomically.</summary>
    public void RunInTransaction(Action action) => InTransaction(action);

    /// <summary>Executes <paramref name="action"/> atomically and returns its result, rolling back state on failure.</summary>
    public T InTransaction<T>(Func<T> action)
    {
        var snapshot = CaptureSnapshot();
        try
        {
            return action();
        }
        catch
        {
            RestoreSnapshot(snapshot);
            throw;
        }
    }

    /// <summary>Validates and applies a JSON payload atomically, checking topology for updated surfaces.</summary>
    public void Apply(JsonNode? payload, ValidationConfig? config = null) =>
        InTransaction(() => ApplyMessages(payload, checkTopology: true, config: config));

    /// <summary>Validates and applies a sequence of messages atomically without final topology checks, returning touched surface IDs.</summary>
    public IReadOnlyList<string> Apply(IEnumerable<JsonObject> messages, ValidationConfig? config = null)
    {
        var arr = new JsonArray();
        foreach (var m in messages)
            arr.Add(m.DeepClone());
        return InTransaction(() => ApplyMessages(arr, checkTopology: false, config: config));
    }

    /// <summary>Validates and applies a sequence of messages atomically, including surface topology checks.</summary>
    public void ApplyAndValidate(IEnumerable<JsonObject> messages, ValidationConfig? config = null)
    {
        var arr = new JsonArray();
        foreach (var m in messages)
            arr.Add(m.DeepClone());
        InTransaction(() => ApplyMessages(arr, checkTopology: true, config: config));
    }

    /// <summary>Validates and applies a payload atomically while deferring surface topology checks.</summary>
    public void ApplyWithoutTopology(JsonNode? payload, ValidationConfig? config = null) =>
        InTransaction(() => ApplyMessages(payload, checkTopology: false, config: config));

    /// <summary>Validates component integrity, reachability, and cycle-freedom across <paramref name="surfaceIds"/> (or all surfaces).</summary>
    public void CheckTopology(IEnumerable<string>? surfaceIds = null, ValidationConfig? config = null)
    {
        var targets = (surfaceIds ?? _surfaces.Keys).Distinct(StringComparer.Ordinal).ToList();
        foreach (var surfaceId in targets)
        {
            if (_assumedSurfaces.Contains(surfaceId))
            {
                if (!_assumesUnknownSurfaces)
                {
                    throw new A2uiIntegrityError(
                        $"Surface '{surfaceId}' received updates but no beginRendering.");
                }

                continue;
            }

            if (!_surfaces.TryGetValue(surfaceId, out var surface))
            {
                continue;
            }

            if (surface.Components.Count == 0)
            {
                continue;
            }

            try
            {
                var orderedIds = surface.OrderedComponents.Select(kv => kv.Key).ToList();
                var rootId = config is not null && config.RootId != "root" ? config.RootId : surface.RootId;
                var effectiveConfig = config is null
                    ? new ValidationConfig(rootId: rootId, allowOrphanComponents: true)
                    : new ValidationConfig(
                        rootId: rootId,
                        allowOrphanComponents: true,
                        allowDanglingReferences: config.AllowDanglingReferences,
                        allowMissingRoot: config.AllowMissingRoot,
                        allowUnknownElements: config.AllowUnknownElements,
                        allowedMessages: config.AllowedMessages,
                        maxDepth: config.MaxDepth,
                        strictIntegrity: false,
                        validateTopology: config.ValidateTopology,
                        validateRecursionAndPaths: config.ValidateRecursionAndPaths);

                ValidationHelpers.ValidateComponentIntegrity(surface.Components, rootId, effectiveConfig, orderedIds, surfaceId);
                var reachable = ValidationHelpers.AnalyzeTopology(surface.Components, rootId, effectiveConfig, orderedIds, surfaceId);
                var allowOrphans = config?.AllowOrphanComponents;
                if (allowOrphans != true)
                {
                    IEnumerable<string> candidates = allowOrphans == false
                        ? surface.Components.Keys
                        : (_baseline.TryGetValue(surfaceId, out var surfBaseline)
                            ? surfBaseline.Keys
                            : (!_checkedSurfaceIds.Contains(surfaceId)
                                ? surface.Components.Keys
                                : Enumerable.Empty<string>()));
                    var unreachable = candidates
                        .Where(id => surface.Components.ContainsKey(id) && !reachable.Contains(id))
                        .OrderBy(id => id, StringComparer.Ordinal)
                        .ToList();
                    if (unreachable.Count > 0)
                    {
                        throw new A2uiIntegrityError($"Component '{unreachable[0]}' is not reachable from '{rootId}'", surfaceId: surfaceId);
                    }
                }
            }
            catch (A2uiError ex)
            {
                ex.AttachSurfaceId(surfaceId);
                throw;
            }
        }

        foreach (var s in targets)
        {
            if (!_assumedSurfaces.Contains(s))
            {
                if (_surfaces.TryGetValue(s, out var sState) && sState.Components.Count > 0)
                {
                    _checkedSurfaceIds.Add(s);
                }

                _baseline.Remove(s);
            }
        }
    }

    /// <summary>Marks <paramref name="surfaceIds"/> as checked and clears their provisional baseline entries.</summary>
    public void MarkChecked(IEnumerable<string> surfaceIds)
    {
        foreach (var surfaceId in surfaceIds)
        {
            if (_surfaces.ContainsKey(surfaceId))
            {
                _checkedSurfaceIds.Add(surfaceId);
            }
            _baseline.Remove(surfaceId);
        }
    }

    /// <summary>Reverts a provisional component update on <paramref name="surfaceId"/> back to its pre-stream baseline.</summary>
    public void DropProvisionalComponent(string surfaceId, string componentId)
    {
        if (!_surfaces.TryGetValue(surfaceId, out var surface))
        {
            return;
        }

        if (!_baseline.TryGetValue(surfaceId, out var surfBaseline) ||
            !surfBaseline.Remove(componentId, out var baseEntry))
        {
            return;
        }

        surface.RemoveComponent(componentId);
        if (baseEntry is { } entry)
        {
            surface.InsertComponent(
                entry.Position,
                new ComponentModel(
                    entry.Component.Id,
                    entry.Component.Type,
                    entry.Component.Catalog,
                    (JsonObject)entry.Component.InternalProperties.DeepClone(),
                    Uax31.CloneMetadata(entry.Component.InternalMetadata)));
        }
    }

    private IReadOnlyList<string> ApplyMessages(JsonNode? payload, bool checkTopology, ValidationConfig? config)
    {
        JsonArray messages;
        if (payload is JsonArray arr)
        {
            messages = arr;
        }
        else if (payload is JsonObject singleObj)
        {
            messages = new JsonArray(singleObj.DeepClone());
        }
        else
        {
            throw new A2uiValidationError(
                "A2UI payload must be a JSON object or array of message objects.",
                details: [new A2uiErrorDetail("", "type_mismatch", "A2UI payload must be a JSON object or array of message objects.")]);
        }

        if (messages.Count == 0)
        {
            throw new A2uiValidationError(
                "A2UI payload must contain at least one message.",
                details: [new A2uiErrorDetail("messages", "invalid_value", "List should have at least 1 item after validation, not 0")]);
        }

        var touchedSurfaceIds = new List<string>();
        var createdOnlySurfaceIds = new HashSet<string>(StringComparer.Ordinal);

        for (var msgIndex = 0; msgIndex < messages.Count; msgIndex++)
        {
            if (messages[msgIndex] is not JsonObject msg)
            {
                var errMsg = $"messages.{msgIndex}: Expected object";
                throw new A2uiValidationError(
                    errMsg,
                    details: [new A2uiErrorDetail($"messages.{msgIndex}", "type_mismatch", "Expected object")]);
            }

            var surfaceId = ExtractSurfaceId(msg);
            try
            {
                ValidationHelpers.ValidateRecursionAndPaths(msg);
                ValidateEnvelopeAndCheckVersion(msg, msgIndex, config);

                if (_protocolVersion == A2uiVersion.V10 && msg["callRendererFunction"] is JsonObject crf)
                {
                    CheckRendererFunctionCall(crf, messages, msgIndex);
                    continue;
                }

                if (!string.IsNullOrEmpty(surfaceId) &&
                    !_surfaces.ContainsKey(surfaceId) &&
                    !IsCreateSurfaceMessage(msg) &&
                    !msg.ContainsKey("deleteSurface"))
                {
                    if (AssumesSurface(surfaceId, messages, msgIndex))
                    {
                        AssumeSurfaceExists(surfaceId, messages, msgIndex);
                    }
                    else
                    {
                        throw new A2uiIntegrityError(
                            $"Surface '{surfaceId}' does not exist; create it before updating.",
                            details: [new A2uiErrorDetail("/surfaceId", "INTEGRITY_ERROR", $"Surface '{surfaceId}' does not exist.", surfaceId)],
                            code: "INTEGRITY_ERROR",
                            surfaceId: surfaceId);
                    }
                }

                ProcessSingleMessage(msg, config, touchedSurfaceIds, createdOnlySurfaceIds);
            }
            catch (A2uiError ex)
            {
                if (!string.IsNullOrEmpty(surfaceId))
                {
                    ex.AttachSurfaceId(surfaceId);
                }

                throw;
            }
        }

        if (checkTopology)
        {
            foreach (var surfaceId in touchedSurfaceIds)
            {
                if (createdOnlySurfaceIds.Contains(surfaceId) || _assumedSurfaces.Contains(surfaceId))
                {
                    continue;
                }

                if (_surfaces.ContainsKey(surfaceId))
                {
                    _checkedSurfaceIds.Add(surfaceId);
                }
            }

            CheckTopology(
                touchedSurfaceIds.Where(sid => !createdOnlySurfaceIds.Contains(sid)),
                config);
        }

        return touchedSurfaceIds;
    }

    private void ValidateEnvelopeAndCheckVersion(JsonObject msg, int msgIndex, ValidationConfig? config)
    {
        if (_protocolVersion == A2uiVersion.V08)
        {
            if (msg.TryGetPropertyValue("version", out var v08VerNode) &&
                v08VerNode is JsonValue v08Val &&
                v08Val.TryGetValue<string>(out var v08Str))
            {
                if (!_compatibleVersions.Contains(v08Str))
                {
                    throw new A2uiValidationError(
                        $"Catalog protocol version '{_protocolVersion.Value()}' does not match message version '{v08Str}'.",
                        details: [new A2uiErrorDetail($"messages.{msgIndex}.version", "invalid_value", $"Input should be 'v0.8', got '{v08Str}'")]);
                }
            }

            ValidateActionEnvelope(msg, msgIndex, V08Actions, requireVersion: false, config);
            return;
        }

        if (!msg.TryGetPropertyValue("version", out var verNode) || verNode is null)
        {
            var expectedVer = _protocolVersion == A2uiVersion.V10 ? "1.0" : "v0.9";
            throw new A2uiValidationError(
                $"messages.{msgIndex}.version: Field required ('{expectedVer}' was expected)",
                details: [new A2uiErrorDetail($"messages.{msgIndex}.version", "missing_field", "Field required")]);
        }

        if (verNode is not JsonValue verVal || !verVal.TryGetValue<string>(out var msgVersion))
        {
            throw new A2uiValidationError(
                $"messages.{msgIndex}.version: Expected string",
                details: [new A2uiErrorDetail($"messages.{msgIndex}.version", "type_mismatch", "Expected string")]);
        }

        if (!_compatibleVersions.Contains(msgVersion))
        {
            var expectedVer = _protocolVersion == A2uiVersion.V10 ? "1.0" : "v0.9";
            throw new A2uiValidationError(
                $"messages.{msgIndex}.version: Input should be '{expectedVer}' ('{expectedVer}' was expected, got '{msgVersion}')",
                details: [new A2uiErrorDetail($"messages.{msgIndex}.version", "invalid_value", $"Input should be '{expectedVer}'")]);
        }

        var actions = _protocolVersion == A2uiVersion.V10 ? V10Actions : V09Actions;
        ValidateActionEnvelope(msg, msgIndex, actions, requireVersion: true, config);
    }

    private void ValidateActionEnvelope(
        JsonObject msg,
        int msgIndex,
        IReadOnlyList<string> validActions,
        bool requireVersion,
        ValidationConfig? config)
    {
        var presentActions = validActions.Where(msg.ContainsKey).ToList();
        if (presentActions.Count != 1)
        {
            var unknownKeys = msg.Select(kv => kv.Key).Where(k => k != "version" && !validActions.Contains(k, StringComparer.Ordinal)).ToList();
            if (unknownKeys.Count > 0)
            {
                var key = unknownKeys[0];
                throw new A2uiValidationError(
                    $"Additional properties are not allowed ('{key}' was unexpected) (Extra inputs are not permitted)",
                    details: [new A2uiErrorDetail($"messages.{msgIndex}.{key}", "extra_field", $"Additional properties are not allowed ('{key}' was unexpected)")]);
            }

            throw new A2uiValidationError(
                $"messages.{msgIndex}: Exactly one A2UI action must be present in message envelope.",
                details: [new A2uiErrorDetail($"messages.{msgIndex}", "invalid_value", "Exactly one A2UI action must be present.")]);
        }

        var action = presentActions[0];
        if (config?.AllowedMessages is { Count: > 0 } allowedMessages &&
            !allowedMessages.Contains(action, StringComparer.Ordinal))
        {
            throw new A2uiValidationError(
                $"Message type '{action}' is not in the allowed_messages list.",
                details: [new A2uiErrorDetail(action, "UNALLOWED_MESSAGE", $"Message type '{action}' is not in the allowed_messages list.")],
                code: "UNALLOWED_MESSAGE");
        }

        foreach (var kv in msg)
        {
            if (kv.Key == action || (requireVersion && kv.Key == "version"))
            {
                continue;
            }

            if (!requireVersion && kv.Key == "version")
            {
                continue;
            }

            throw new A2uiValidationError(
                $"Additional properties are not allowed ('{kv.Key}' was unexpected) (Extra inputs are not permitted)",
                details: [new A2uiErrorDetail($"messages.{msgIndex}.{kv.Key}", "extra_field", $"Additional properties are not allowed ('{kv.Key}' was unexpected)")]);
        }

        if (msg[action] is not JsonObject body)
        {
            throw new A2uiValidationError(
                $"messages.{msgIndex}.{action}: Expected object (Input should be a valid dictionary)",
                details: [new A2uiErrorDetail($"messages.{msgIndex}.{action}", "type_mismatch", "Expected object")]);
        }

        ValidateActionBodyFields(action, body, msgIndex);
    }

    private void ValidateActionBodyFields(string action, JsonObject body, int msgIndex)
    {
        switch (action)
        {
            case "beginRendering":
                RequireStringField(body, "surfaceId", action, msgIndex);
                RequireStringField(body, "root", action, msgIndex);
                OptionalStringField(body, "catalogId", action, msgIndex);
                OptionalObjectField(body, "styles", action, msgIndex);
                RejectExtraBodyFields(body, action, msgIndex, ["surfaceId", "root", "catalogId", "styles"]);
                break;

            case "surfaceUpdate":
                RequireStringField(body, "surfaceId", action, msgIndex);
                RequireArrayField(body, "components", action, msgIndex, minItems: 1);
                RejectExtraBodyFields(body, action, msgIndex, ["surfaceId", "components"]);
                break;

            case "dataModelUpdate":
                RequireStringField(body, "surfaceId", action, msgIndex);
                OptionalStringField(body, "path", action, msgIndex);
                RequireArrayField(body, "contents", action, msgIndex);
                RejectExtraBodyFields(body, action, msgIndex, ["surfaceId", "path", "contents"]);
                ValidateV08DataModelContents(body["contents"]!.AsArray(), $"messages.{msgIndex}.dataModelUpdate.contents");
                break;

            case "createSurface":
                RequireStringField(body, "surfaceId", action, msgIndex);
                if (_protocolVersion == A2uiVersion.V10)
                {
                    OptionalStringField(body, "catalogId", action, msgIndex);
                    OptionalObjectField(body, "theme", action, msgIndex);
                    OptionalBooleanField(body, "sendDataModel", action, msgIndex);
                    OptionalArrayField(body, "components", action, msgIndex, minItems: 1);
                    OptionalObjectField(body, "dataModel", action, msgIndex);
                    OptionalObjectField(body, "metadata", action, msgIndex);
                    RejectExtraBodyFields(body, action, msgIndex, ["surfaceId", "catalogId", "theme", "sendDataModel", "components", "dataModel", "metadata"]);
                }
                else
                {
                    RequireStringField(body, "catalogId", action, msgIndex);
                    OptionalObjectField(body, "theme", action, msgIndex);
                    OptionalBooleanField(body, "sendDataModel", action, msgIndex);
                    RejectExtraBodyFields(body, action, msgIndex, ["surfaceId", "catalogId", "theme", "sendDataModel"]);
                }

                break;

            case "updateComponents":
                RequireStringField(body, "surfaceId", action, msgIndex);
                RequireArrayField(body, "components", action, msgIndex, minItems: 1);
                RejectExtraBodyFields(body, action, msgIndex, ["surfaceId", "components"]);
                break;

            case "updateDataModel":
                RequireStringField(body, "surfaceId", action, msgIndex);
                OptionalStringField(body, "path", action, msgIndex);
                if (_protocolVersion == A2uiVersion.V10)
                {
                    if (!body.ContainsKey("value"))
                    {
                        var path = $"messages.{msgIndex}.{action}.value";
                        throw new A2uiValidationError(
                            $"{path}: 'value' is a required property (Field required)",
                            details: [new A2uiErrorDetail(path, "missing_field", "'value' is a required property")]);
                    }
                }

                RejectExtraBodyFields(body, action, msgIndex, ["surfaceId", "path", "value"]);
                break;

            case "deleteSurface":
                RequireStringField(body, "surfaceId", action, msgIndex);
                RejectExtraBodyFields(body, action, msgIndex, ["surfaceId"]);
                break;

            case "callRendererFunction":
                var fnCallId = body["functionCallId"] is JsonValue fcVal && fcVal.TryGetValue<string>(out var fcStr)
                    ? fcStr
                    : null;
                try
                {
                    if (body.ContainsKey("surfaceId"))
                    {
                        RequireStringField(body, "surfaceId", action, msgIndex);
                    }

                    RequireStringField(body, "functionCallId", action, msgIndex);
                    if (!body.TryGetPropertyValue("callFunction", out var cfNode) || cfNode is null)
                    {
                        var path = $"messages.{msgIndex}.{action}.callFunction";
                        throw new A2uiValidationError(
                            $"{path}: 'callFunction' is a required property (Field required)",
                            details: [new A2uiErrorDetail(path, "missing_field", "'callFunction' is a required property")]);
                    }

                    if (cfNode is not JsonObject cfObj)
                    {
                        var path = $"messages.{msgIndex}.{action}.callFunction";
                        throw new A2uiValidationError(
                            $"{path}: 'callFunction' is not of type 'object' (Input should be a valid dictionary)",
                            details: [new A2uiErrorDetail(path, "type_mismatch", "Expected object")]);
                    }

                    RequireStringField(cfObj, "@call", $"{action}.callFunction", msgIndex);
                    RequireStringField(cfObj, "catalogId", $"{action}.callFunction", msgIndex);
                    if (cfObj.ContainsKey("args") && cfObj["args"] is not JsonObject)
                    {
                        var argsNode = cfObj["args"];
                        var path = $"messages.{msgIndex}.{action}.callFunction.args";
                        throw new A2uiValidationError(
                            $"{path}: '{argsNode?.ToJsonString() ?? "null"}' is not of type 'object' (Input should be a valid dictionary)",
                            details: [new A2uiErrorDetail(path, "type_mismatch", "Expected object")]);
                    }

                    RejectExtraBodyFields(cfObj, $"{action}.callFunction", msgIndex, ["@call", "args", "catalogId"]);
                    RejectExtraBodyFields(body, action, msgIndex, ["surfaceId", "functionCallId", "callFunction"]);
                }
                catch (A2uiValidationError ex) when (ex.Code != RpcErrorCodes.InvalidFunctionCall)
                {
                    throw new A2uiValidationError(
                        ex.Message,
                        details: ex.Details,
                        code: RpcErrorCodes.InvalidFunctionCall,
                        path: ex.Path,
                        surfaceId: ex.SurfaceId,
                        functionCallId: fnCallId ?? ex.FunctionCallId,
                        innerException: ex);
                }
                break;
        }
    }

    private static void RequireStringField(JsonObject obj, string field, string action, int msgIndex)
    {
        if (!obj.TryGetPropertyValue(field, out var node) || node is null)
        {
            var path = $"messages.{msgIndex}.{action}.{field}";
            throw new A2uiValidationError(
                $"{path}: '{field}' is a required property (Field required)",
                details: [new A2uiErrorDetail(path, "missing_field", $"'{field}' is a required property")]);
        }

        if (node is not JsonValue val || !val.TryGetValue<string>(out var str) || str.Length == 0)
        {
            var path = $"messages.{msgIndex}.{action}.{field}";
            throw new A2uiValidationError(
                $"{path}: '{node.ToJsonString()}' is not of type 'string' (Input should be a valid string)",
                details: [new A2uiErrorDetail(path, "type_mismatch", "Expected non-empty string")]);
        }
    }

    private static void OptionalStringField(JsonObject obj, string field, string action, int msgIndex)
    {
        if (!obj.TryGetPropertyValue(field, out var node) || node is null)
        {
            return;
        }

        if (node is not JsonValue val || !val.TryGetValue<string>(out _))
        {
            var path = $"messages.{msgIndex}.{action}.{field}";
            throw new A2uiValidationError(
                $"{path}: '{node.ToJsonString()}' is not of type 'string' (Input should be a valid string)",
                details: [new A2uiErrorDetail(path, "type_mismatch", "Expected string")]);
        }
    }

    private static void OptionalBooleanField(JsonObject obj, string field, string action, int msgIndex)
    {
        if (!obj.TryGetPropertyValue(field, out var node) || node is null)
        {
            return;
        }

        if (node is not JsonValue val || !val.TryGetValue<bool>(out _))
        {
            var path = $"messages.{msgIndex}.{action}.{field}";
            throw new A2uiValidationError(
                $"{path}: '{node.ToJsonString()}' is not of type 'boolean' (Input should be a valid boolean)",
                details: [new A2uiErrorDetail(path, "type_mismatch", "Expected boolean")]);
        }
    }

    private static void OptionalObjectField(JsonObject obj, string field, string action, int msgIndex)
    {
        if (!obj.TryGetPropertyValue(field, out var node) || node is null)
        {
            return;
        }

        if (node is not JsonObject)
        {
            var path = $"messages.{msgIndex}.{action}.{field}";
            throw new A2uiValidationError(
                $"{path}: '{node.ToJsonString()}' is not of type 'object' (Input should be a valid dictionary)",
                details: [new A2uiErrorDetail(path, "type_mismatch", "Expected object")]);
        }
    }

    private static void RequireArrayField(JsonObject obj, string field, string action, int msgIndex, int minItems = 0)
    {
        if (!obj.TryGetPropertyValue(field, out var node) || node is null)
        {
            var path = $"messages.{msgIndex}.{action}.{field}";
            throw new A2uiValidationError(
                $"{path}: '{field}' is a required property (Field required)",
                details: [new A2uiErrorDetail(path, "missing_field", $"'{field}' is a required property")]);
        }

        if (node is not JsonArray arr)
        {
            var path = $"messages.{msgIndex}.{action}.{field}";
            throw new A2uiValidationError(
                $"{path}: '{node.ToJsonString()}' is not of type 'array' (Input should be a valid list)",
                details: [new A2uiErrorDetail(path, "type_mismatch", "Expected array")]);
        }

        if (arr.Count < minItems)
        {
            var path = $"messages.{msgIndex}.{action}.{field}";
            throw new A2uiValidationError(
                $"{path}: List should have at least {minItems} item after validation, not {arr.Count}",
                details: [new A2uiErrorDetail(path, "invalid_value", $"List should have at least {minItems} item")]);
        }
    }

    private static void OptionalArrayField(JsonObject obj, string field, string action, int msgIndex, int minItems = 0)
    {
        if (!obj.TryGetPropertyValue(field, out var node) || node is null)
        {
            return;
        }

        if (node is not JsonArray arr)
        {
            var path = $"messages.{msgIndex}.{action}.{field}";
            throw new A2uiValidationError(
                $"{path}: '{node.ToJsonString()}' is not of type 'array' (Input should be a valid list)",
                details: [new A2uiErrorDetail(path, "type_mismatch", "Expected array")]);
        }

        if (arr.Count < minItems)
        {
            var path = $"messages.{msgIndex}.{action}.{field}";
            throw new A2uiValidationError(
                $"{path}: List should have at least {minItems} item after validation, not {arr.Count}",
                details: [new A2uiErrorDetail(path, "invalid_value", $"List should have at least {minItems} item")]);
        }
    }

    private static void RejectExtraBodyFields(
        JsonObject obj,
        string action,
        int msgIndex,
        IReadOnlyList<string> allowedFields)
    {
        foreach (var kv in obj)
        {
            if (!allowedFields.Contains(kv.Key, StringComparer.Ordinal))
            {
                var path = $"messages.{msgIndex}.{action}.{kv.Key}";
                throw new A2uiValidationError(
                    $"{path}: Additional properties are not allowed ('{kv.Key}' was unexpected) (Extra inputs are not permitted)",
                    details: [new A2uiErrorDetail(path, "extra_field", $"Additional properties are not allowed ('{kv.Key}' was unexpected)")]);
            }
        }
    }

    private void ProcessSingleMessage(
        JsonObject msg,
        ValidationConfig? config,
        List<string> touchedSurfaceIds,
        HashSet<string> createdOnlySurfaceIds)
    {
        if (msg["beginRendering"] is JsonObject br)
        {
            ApplyBeginRendering(br, config, touchedSurfaceIds, createdOnlySurfaceIds);
        }
        else if (msg["surfaceUpdate"] is JsonObject su)
        {
            ApplySurfaceUpdate(msg, su, config, touchedSurfaceIds, createdOnlySurfaceIds);
        }
        else if (msg["dataModelUpdate"] is JsonObject dmu)
        {
            ApplyDataModelUpdate(msg, dmu, touchedSurfaceIds);
        }
        else if (msg["createSurface"] is JsonObject cs)
        {
            ApplyCreateSurface(cs, config, touchedSurfaceIds, createdOnlySurfaceIds);
        }
        else if (msg["updateComponents"] is JsonObject uc)
        {
            ApplyUpdateComponents(uc, config, touchedSurfaceIds, createdOnlySurfaceIds);
        }
        else if (msg["updateDataModel"] is JsonObject udm)
        {
            ApplyUpdateDataModel(udm, touchedSurfaceIds);
        }
        else if (msg["deleteSurface"] is JsonObject ds)
        {
            ApplyDeleteSurface(ds, touchedSurfaceIds, createdOnlySurfaceIds);
        }
    }

    private void ApplyBeginRendering(
        JsonObject br,
        ValidationConfig? config,
        List<string> touchedSurfaceIds,
        HashSet<string> createdOnlySurfaceIds)
    {
        var sid = br["surfaceId"]!.GetValue<string>();
        var root = br["root"]?.GetValue<string>() ?? "root";
        var catId = br["catalogId"]?.GetValue<string>();
        var styles = br["styles"] as JsonObject;
        var cat = ResolveCreateCatalog(catId, sid);

        if (styles is not null && cat is not null)
        {
            new PayloadValidator(cat, config).ValidateTheme(styles, sid);
        }

        if (_pending.Remove(sid, out var pendingMsgs))
        {
            _surfaces.Remove(sid);
            _assumedSurfaces.Remove(sid);
            _checkedSurfaceIds.Remove(sid);

            _surfaces[sid] = CreateV08SurfaceState(sid, cat, root, styles);
            RecordTouched(touchedSurfaceIds, sid);
            createdOnlySurfaceIds.Add(sid);

            foreach (var pendingMsg in pendingMsgs)
            {
                ProcessSingleMessage(pendingMsg, config, touchedSurfaceIds, createdOnlySurfaceIds);
            }

            return;
        }

        if (_surfaces.TryGetValue(sid, out var existing))
        {
            existing.RootId = root;
            if (styles is not null)
            {
                existing.Theme = styles;
            }
        }
        else
        {
            _surfaces[sid] = CreateV08SurfaceState(sid, cat, root, styles);
        }

        _assumedSurfaces.Remove(sid);
        RecordTouched(touchedSurfaceIds, sid);
        if (_surfaces[sid].Components.Count == 0)
        {
            createdOnlySurfaceIds.Add(sid);
        }
    }

    private SurfaceState CreateV08SurfaceState(string sid, A2uiCatalog? cat, string root, JsonObject? styles) =>
        new(
            id: sid,
            defaultCatalog: cat ?? _catalogs[0],
            availableCatalogs: _catalogMap,
            rootId: root,
            theme: styles,
            protocolVersion: _protocolVersion);

    private void ApplySurfaceUpdate(
        JsonObject msg,
        JsonObject su,
        ValidationConfig? config,
        List<string> touchedSurfaceIds,
        HashSet<string> createdOnlySurfaceIds)
    {
        var sid = su["surfaceId"]!.GetValue<string>();
        var comps = su["components"]!.AsArray();
        RecordTouched(touchedSurfaceIds, sid);
        createdOnlySurfaceIds.Remove(sid);
        ApplyComponentsToSurface(_surfaces[sid], comps, isV08: true, config);
        if (_pending.TryGetValue(sid, out var pendingList))
        {
            pendingList.Add((JsonObject)msg.DeepClone());
        }
    }

    private void ApplyDataModelUpdate(
        JsonObject msg,
        JsonObject dmu,
        List<string> touchedSurfaceIds)
    {
        var sid = dmu["surfaceId"]!.GetValue<string>();
        var path = dmu["path"]?.GetValue<string>() ?? "/";
        var contents = dmu["contents"]!.AsArray();
        var value = ParseV08DataModelContents(contents);
        RecordTouched(touchedSurfaceIds, sid);
        SetSurfaceDataModel(sid, path, value);

        if (_pending.TryGetValue(sid, out var pendingList))
        {
            pendingList.Add((JsonObject)msg.DeepClone());
        }
    }

    private void ApplyCreateSurface(
        JsonObject cs,
        ValidationConfig? config,
        List<string> touchedSurfaceIds,
        HashSet<string> createdOnlySurfaceIds)
    {
        var sid = cs["surfaceId"]!.GetValue<string>();
        if (_surfaces.ContainsKey(sid))
        {
            throw new A2uiIntegrityError(
                $"Surface '{sid}' already exists.",
                details: [new A2uiErrorDetail("surfaceId", "INTEGRITY_ERROR", $"Surface '{sid}' already exists.", sid)],
                code: "INTEGRITY_ERROR",
                surfaceId: sid);
        }

        var catId = cs["catalogId"]?.GetValue<string>();
        var theme = cs["theme"] as JsonObject;
        var sendDataModel = cs["sendDataModel"] is JsonValue sdm && sdm.TryGetValue<bool>(out var sb) && sb;
        var metadata = cs["metadata"] as JsonObject;

        var cat = ResolveCreateCatalog(catId, sid);
        if (theme is not null && cat is not null)
        {
            new PayloadValidator(cat, config).ValidateTheme(theme, sid);
        }

        var surf = new SurfaceState(
            id: sid,
            defaultCatalog: cat,
            availableCatalogs: _catalogMap,
            rootId: config?.RootId ?? "root",
            sendDataModel: sendDataModel,
            theme: theme,
            metadata: metadata,
            protocolVersion: _protocolVersion);

        if (cs["dataModel"] is JsonObject initialData)
        {
            surf.DataModel.Set("/", initialData);
        }

        _surfaces[sid] = surf;
        _checkedSurfaceIds.Remove(sid);
        _assumedSurfaces.Remove(sid);
        _pending.Remove(sid);
        RecordTouched(touchedSurfaceIds, sid);

        if (cs["components"] is JsonArray inlineComps)
        {
            createdOnlySurfaceIds.Remove(sid);
            ApplyComponentsToSurface(surf, inlineComps, isV08: false, config);
        }
        else
        {
            createdOnlySurfaceIds.Add(sid);
        }
    }

    private void ApplyUpdateComponents(
        JsonObject uc,
        ValidationConfig? config,
        List<string> touchedSurfaceIds,
        HashSet<string> createdOnlySurfaceIds)
    {
        var sid = uc["surfaceId"]!.GetValue<string>();
        var comps = uc["components"]!.AsArray();
        RecordTouched(touchedSurfaceIds, sid);
        createdOnlySurfaceIds.Remove(sid);
        ApplyComponentsToSurface(_surfaces[sid], comps, isV08: false, config);
    }

    private void ApplyUpdateDataModel(JsonObject udm, List<string> touchedSurfaceIds)
    {
        var sid = udm["surfaceId"]!.GetValue<string>();
        var path = udm["path"]?.GetValue<string>() ?? "/";
        udm.TryGetPropertyValue("value", out var valNode);
        RecordTouched(touchedSurfaceIds, sid);
        SetSurfaceDataModel(sid, path, valNode);
    }

    private void ApplyDeleteSurface(
        JsonObject ds,
        List<string> touchedSurfaceIds,
        HashSet<string> createdOnlySurfaceIds)
    {
        var sid = ds["surfaceId"]!.GetValue<string>();
        _surfaces.Remove(sid);
        _checkedSurfaceIds.Remove(sid);
        _assumedSurfaces.Remove(sid);
        _pending.Remove(sid);
        _baseline.Remove(sid);
        RecordTouched(touchedSurfaceIds, sid);
        createdOnlySurfaceIds.Remove(sid);
    }

    private void SetSurfaceDataModel(string sid, string path, JsonNode? value)
    {
        try
        {
            _surfaces[sid].DataModel.Set(path, value);
        }
        catch (A2uiValidationError ex)
        {
            throw new A2uiValidationError(
                ex.Message,
                details: ex.Details,
                code: ex.Code ?? "VALIDATION_FAILED",
                path: ex.Path ?? "/path",
                surfaceId: ex.SurfaceId ?? sid,
                functionCallId: ex.FunctionCallId,
                innerException: ex);
        }
        catch (A2uiDataError ex)
        {
            throw new A2uiDataError(ex.Message, path: path, surfaceId: sid, innerException: ex);
        }
    }

    private void ApplyComponentsToSurface(
        SurfaceState surface,
        JsonArray components,
        bool isV08,
        ValidationConfig? config)
    {
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var batchIndexMap = new Dictionary<string, int>(StringComparer.Ordinal);
        var parsedModels = new List<ComponentModel>(components.Count);

        for (var idx = 0; idx < components.Count; idx++)
        {
            if (components[idx] is not JsonObject rawComp)
            {
                throw new A2uiValidationError(
                    $"components.{idx}: Component must be an object",
                    details: [new A2uiErrorDetail($"/components/{idx}", "type_mismatch", "Component must be an object", surface.Id)],
                    path: $"/components/{idx}",
                    surfaceId: surface.Id);
            }

            JsonObject normalizedComp;
            string compId;
            string compType;

            if (isV08)
            {
                (compId, compType, normalizedComp) = NormalizeV08Component(rawComp, idx, surface.Id);
            }
            else
            {
                if (!rawComp.TryGetPropertyValue("id", out var idNode) ||
                    idNode is not JsonValue idVal ||
                    !idVal.TryGetValue<string>(out var rawId) ||
                    string.IsNullOrEmpty(rawId))
                {
                    throw new A2uiValidationError(
                        $"components.{idx}.id: 'id' is a required property",
                        details: [new A2uiErrorDetail($"/components/{idx}/id", "missing_field", "'id' is a required property", surface.Id)],
                        path: $"/components/{idx}/id",
                        surfaceId: surface.Id);
                }

                if (!rawComp.TryGetPropertyValue("component", out var typeNode) ||
                    typeNode is not JsonValue typeVal ||
                    !typeVal.TryGetValue<string>(out var rawType) ||
                    string.IsNullOrEmpty(rawType))
                {
                    throw new A2uiValidationError(
                        $"components.{idx}.component: 'component' is a required property",
                        details: [new A2uiErrorDetail($"/components/{idx}/component", "missing_field", "'component' is a required property", surface.Id)],
                        path: $"/components/{idx}/component",
                        surfaceId: surface.Id);
                }

                compId = rawId;
                compType = rawType;
                normalizedComp = rawComp;
            }

            if (!seenIds.Add(compId))
            {
                throw new A2uiIntegrityError(
                    $"Duplicate component ID in payload: '{compId}'",
                    details: [new A2uiErrorDetail($"/components/{idx}/id", "INTEGRITY_ERROR", $"Duplicate component ID: '{compId}'", surface.Id)],
                    code: "INTEGRITY_ERROR",
                    path: $"/components/{idx}/id",
                    surfaceId: surface.Id);
            }

            batchIndexMap[compId] = idx;
            var targetCatalog = ResolveComponentCatalog(surface, normalizedComp, compId, compType, idx);
            new PayloadValidator(targetCatalog, config).ValidateComponent(normalizedComp, idx, surface.Id);

            ValidateCrossCatalogNestedCalls(surface, targetCatalog, normalizedComp, compId, compType, idx, config);

            var (props, meta) = SplitComponentEnvelope(targetCatalog, compType, normalizedComp);
            parsedModels.Add(new ComponentModel(compId, compType, targetCatalog, props, meta));
        }

        if (parsedModels.Count > 0)
        {
            if (!_baseline.TryGetValue(surface.Id, out var surfBaseline))
            {
                surfBaseline = new Dictionary<string, (int Position, ComponentModel Component)?>(StringComparer.Ordinal);
                _baseline[surface.Id] = surfBaseline;
            }

            foreach (var model in parsedModels)
            {
                if (!surfBaseline.ContainsKey(model.Id))
                {
                    if (surface.GetComponent(model.Id) is { } prev)
                    {
                        var pos = surface.GetComponentIndex(model.Id);
                        surfBaseline[model.Id] = (
                            pos >= 0 ? pos : int.MaxValue,
                            new ComponentModel(
                                prev.Id,
                                prev.Type,
                                prev.Catalog,
                                (JsonObject)prev.InternalProperties.DeepClone(),
                                Uax31.CloneMetadata(prev.InternalMetadata)));
                    }
                    else
                    {
                        surfBaseline[model.Id] = null;
                    }
                }
            }
        }

        foreach (var model in parsedModels)
        {
            if (surface.GetComponent(model.Id) is { } existing && existing.Type == model.Type && ReferenceEquals(existing.Catalog, model.Catalog))
            {
                existing.ApplyUpdate(model.InternalProperties, model.InternalMetadata);
            }
            else
            {
                surface.SetComponent(model);
            }
        }

        var orderedIds = surface.OrderedComponents.Select(kv => kv.Key).ToList();
        ValidationHelpers.AnalyzeTopology(
            surface.Components,
            surface.RootId,
            InProgressValidationConfig,
            orderedIds,
            surface.Id);
        var checksComposition = surface.OrderedComponents.Any(kv => ValidationHelpers.DeclaresCompositionRules(kv.Value.Catalog));
        if (checksComposition)
        {
            ValidationHelpers.ValidateCompositionConstraints(
                surface.Components,
                surface.RootId,
                batchIndexMap,
                surface.Id,
                orderedIds);
        }
    }

    private (string Id, string Type, JsonObject Normalized) NormalizeV08Component(
        JsonObject rawComp,
        int idx,
        string surfaceId)
    {
        if (!rawComp.TryGetPropertyValue("id", out var idNode) ||
            idNode is not JsonValue idVal ||
            !idVal.TryGetValue<string>(out var compId) ||
            string.IsNullOrEmpty(compId))
        {
            throw new A2uiValidationError(
                $"components.{idx}.id: 'id' is a required property",
                details: [new A2uiErrorDetail($"/components/{idx}/id", "missing_field", "'id' is a required property", surfaceId)],
                path: $"/components/{idx}/id",
                surfaceId: surfaceId);
        }

        if (!rawComp.TryGetPropertyValue("component", out var compNode) || compNode is not JsonObject compWrapper || compWrapper.Count != 1)
        {
            throw new A2uiValidationError(
                $"components.{idx}.component: 'component' must be a single-key object",
                details: [new A2uiErrorDetail($"/components/{idx}/component", "type_mismatch", "'component' must be a single-key object", surfaceId)],
                path: $"/components/{idx}/component",
                surfaceId: surfaceId);
        }

        var kv = compWrapper.First();
        var compType = kv.Key;
        if (kv.Value is not JsonObject propsObj)
        {
            throw new A2uiValidationError(
                $"components.{idx}.component.{compType}: properties must be an object",
                details: [new A2uiErrorDetail($"/components/{idx}/component/{compType}", "type_mismatch", "Properties must be an object", surfaceId)],
                path: $"/components/{idx}/component/{compType}",
                surfaceId: surfaceId);
        }

        var flat = (JsonObject)propsObj.DeepClone();
        flat["id"] = compId;
        flat["component"] = compType;
        return (compId, compType, flat);
    }

    private A2uiCatalog ResolveComponentCatalog(
        SurfaceState surface,
        JsonObject comp,
        string compId,
        string compType,
        int compIndex)
    {
        if (_protocolVersion != A2uiVersion.V10)
        {
            return surface.DefaultCatalog ?? _catalogs[0];
        }

        string? compCatId = null;
        if (comp.TryGetPropertyValue("@catalogId", out var atCatNode) &&
            atCatNode is JsonValue atCatVal &&
            atCatVal.TryGetValue<string>(out var atCatStr))
        {
            compCatId = atCatStr;
        }
        else if (comp.TryGetPropertyValue("catalogId", out var bareCatNode) &&
                 bareCatNode is JsonValue bareCatVal &&
                 bareCatVal.TryGetValue<string>(out var bareCatStr))
        {
            var checkCat = surface.DefaultCatalog
                ?? (surface.AvailableCatalogs.TryGetValue(bareCatStr, out var found) ? found : null);
            var customProps = checkCat?.GetCustomEnvelopeProperties(compType);
            if (customProps is null || !customProps.Contains("catalogId"))
            {
                compCatId = bareCatStr;
            }
        }

        if (compCatId is not null)
        {
            if (!surface.AvailableCatalogs.TryGetValue(compCatId, out var cat))
            {
                var ptr = $"/components/{compIndex}";
                var msg = $"Catalog '{compCatId}' for component '{compId}' not found in available catalogs.";
                throw new A2uiValidationError(
                    msg,
                    details: [new A2uiErrorDetail(ptr, "CATALOG_NOT_FOUND", msg, surface.Id)],
                    code: "CATALOG_NOT_FOUND",
                    path: ptr,
                    surfaceId: surface.Id);
            }

            return cat;
        }

        if (surface.DefaultCatalog is null)
        {
            var ptr = $"/components/{compIndex}";
            var msg = $"Surface '{surface.Id}' has no default catalogId; component '{compId}' must specify '@catalogId' or 'catalogId'.";
            throw new A2uiValidationError(
                msg,
                details: [new A2uiErrorDetail(ptr, "MISSING_CATALOG_ID", msg, surface.Id)],
                code: "MISSING_CATALOG_ID",
                path: ptr,
                surfaceId: surface.Id);
        }

        return surface.DefaultCatalog;
    }

    private void ValidateCrossCatalogNestedCalls(
        SurfaceState surface,
        A2uiCatalog compCatalog,
        JsonObject comp,
        string compId,
        string compType,
        int compIndex,
        ValidationConfig? config)
    {
        if (_protocolVersion != A2uiVersion.V10)
        {
            return;
        }

        var customProps = compCatalog.GetCustomEnvelopeProperties(compType);
        var compIsDefault = ReferenceEquals(compCatalog, surface.DefaultCatalog);

        void Walk(JsonNode? node, string dotPath)
        {
            if (node is JsonObject obj)
            {
                if (obj.TryGetPropertyValue("@call", out var callNode) &&
                    callNode is JsonValue cv &&
                    cv.TryGetValue<string>(out var fnName) &&
                    !PayloadValidator.IsSystemFunctionName(fnName))
                {
                    var callCatId = obj.TryGetPropertyValue("catalogId", out var cidNode) &&
                                    cidNode is JsonValue cidVal &&
                                    cidVal.TryGetValue<string>(out var cidStr)
                        ? cidStr
                        : null;

                    var alreadyChecked = PayloadValidator.NestedCallRunsInCatalog(
                        callCatId,
                        compCatalog.CatalogId,
                        compIsDefault);

                    if (!alreadyChecked)
                    {
                        var callPath = string.IsNullOrEmpty(dotPath)
                            ? $"components.{compId}"
                            : $"components.{compId}.{dotPath}";
                        var ptr = $"/components/{compIndex}" + (string.IsNullOrEmpty(dotPath) ? "" : PayloadValidator.ToJsonPointer(dotPath));

                        A2uiCatalog? targetCat;
                        if (callCatId is not null)
                        {
                            if (!surface.AvailableCatalogs.TryGetValue(callCatId, out targetCat))
                            {
                                var msg = $"Catalog '{callCatId}' for function call '{fnName}' not found.";
                                throw new A2uiValidationError(
                                    msg,
                                    details: [new A2uiErrorDetail(callPath, "CATALOG_NOT_FOUND", msg, surface.Id)],
                                    code: "CATALOG_NOT_FOUND",
                                    path: ptr,
                                    surfaceId: surface.Id);
                            }
                        }
                        else
                        {
                            targetCat = surface.DefaultCatalog;
                            if (targetCat is null)
                            {
                                var msg = $"Surface '{surface.Id}' has no default catalogId; function call '{fnName}' must specify 'catalogId'.";
                                throw new A2uiValidationError(
                                    msg,
                                    details: [new A2uiErrorDetail(callPath, "MISSING_CATALOG_ID", msg, surface.Id)],
                                    code: "MISSING_CATALOG_ID",
                                    path: ptr,
                                    surfaceId: surface.Id);
                            }
                        }

                        try
                        {
                            PayloadValidator.CheckRendererMayCall(targetCat, fnName);
                            obj.TryGetPropertyValue("args", out var fnArgs);
                            new PayloadValidator(targetCat, config).ValidateFunction(fnName, fnArgs);
                        }
                        catch (A2uiValidationError ex)
                        {
                            var rebased = PayloadValidator.RebaseFunctionErrorDetails(ex, fnName, callPath);
                            var summary = string.Join("\n", rebased.Select(d => $"{d.Path}: {d.Message}"));
                            throw new A2uiValidationError(summary, details: rebased, path: ptr, surfaceId: surface.Id);
                        }
                    }
                }

                foreach (var kv in obj)
                {
                    if (kv.Key is "id" or "component")
                    {
                        continue;
                    }

                    if (string.IsNullOrEmpty(dotPath))
                    {
                        if (kv.Key is "@catalogId" or "@metadata")
                        {
                            continue;
                        }

                        if (kv.Key == "catalogId" && !customProps.Contains("catalogId"))
                        {
                            continue;
                        }

                        if (kv.Key == "metadata" && !customProps.Contains("metadata"))
                        {
                            continue;
                        }
                    }

                    var nextPath = string.IsNullOrEmpty(dotPath) ? kv.Key : $"{dotPath}.{kv.Key}";
                    Walk(kv.Value, nextPath);
                }
            }
            else if (node is JsonArray arr)
            {
                for (var i = 0; i < arr.Count; i++)
                {
                    var nextPath = string.IsNullOrEmpty(dotPath) ? i.ToString() : $"{dotPath}.{i}";
                    Walk(arr[i], nextPath);
                }
            }
        }

        Walk(comp, string.Empty);
    }

    private (JsonObject Properties, JsonObject? Metadata) SplitComponentEnvelope(
        A2uiCatalog catalog,
        string compType,
        JsonObject comp)
    {
        var props = new JsonObject();
        JsonObject? metadata = null;

        if (_protocolVersion != A2uiVersion.V10)
        {
            foreach (var kv in comp)
            {
                if (kv.Key is "id" or "component")
                {
                    continue;
                }

                props[kv.Key] = kv.Value?.DeepClone();
            }

            return (props, null);
        }

        var customProps = catalog.GetCustomEnvelopeProperties(compType);
        foreach (var kv in comp)
        {
            if (kv.Key is "id" or "component" or "@catalogId")
            {
                continue;
            }

            if (kv.Key == "catalogId" && !customProps.Contains("catalogId"))
            {
                continue;
            }

            if (kv.Key == "@metadata" || (kv.Key == "metadata" && !customProps.Contains("metadata")))
            {
                metadata = kv.Value as JsonObject;
                continue;
            }

            var propKey = kv.Key switch
            {
                "@accessibility" => "accessibility",
                "@checks" => "checks",
                _ => kv.Key,
            };
            props[propKey] = UnescapeDynamicKeys(kv.Value);
        }

        return (props, metadata);
    }

    /// <summary>
    /// A doubled '@' prefix escapes a literal '@' key in a dynamic value: '@@path' is the
    /// plain key '@path'. The renderer unescapes such keys when it resolves dynamic values,
    /// so the stored component holds the unescaped keys; only single-'@' keys are reserved
    /// directives (see <see cref="PayloadValidator.ValidateReservedDirectives"/>).
    /// </summary>
    private static JsonNode? UnescapeDynamicKeys(JsonNode? value)
    {
        switch (value)
        {
            case JsonObject obj:
                var unescaped = new JsonObject();
                foreach (var kv in obj)
                {
                    var key = kv.Key.StartsWith("@@", StringComparison.Ordinal) ? kv.Key[1..] : kv.Key;
                    unescaped[key] = UnescapeDynamicKeys(kv.Value);
                }

                return unescaped;
            case JsonArray arr:
                var items = new JsonArray();
                foreach (var item in arr)
                {
                    items.Add(UnescapeDynamicKeys(item));
                }

                return items;
            default:
                return value?.DeepClone();
        }
    }

    private void CheckRendererFunctionCall(JsonObject callBody, JsonArray messages, int msgIndex)
    {
        var surfaceId = callBody["surfaceId"] is JsonValue sidVal && sidVal.TryGetValue<string>(out var sidStr)
            ? sidStr
            : null;
        var functionCallId = callBody["functionCallId"]!.GetValue<string>();
        var cf = callBody["callFunction"]!.AsObject();
        var fnName = cf["@call"]!.GetValue<string>();
        cf.TryGetPropertyValue("args", out var fnArgs);
        var callCatId = cf["catalogId"]!.GetValue<string>();

        if (surfaceId is not null &&
            !_surfaces.ContainsKey(surfaceId) &&
            !(_assumesUnknownSurfaces && AssumesSurface(surfaceId, messages, msgIndex)))
        {
            const string path = "/callRendererFunction/surfaceId";
            var msg = $"Function call '{functionCallId}' names surface '{surfaceId}', which does not exist.";
            throw new A2uiValidationError(
                msg,
                details: [new A2uiErrorDetail(path, "INVALID_FUNCTION_CALL", msg, surfaceId)],
                code: "INVALID_FUNCTION_CALL",
                path: path,
                surfaceId: surfaceId,
                functionCallId: functionCallId);
        }

        if (PayloadValidator.IsSystemFunctionName(fnName))
        {
            const string path = "/callRendererFunction/callFunction/@call";
            var msg = $"System function '{fnName}' cannot be called via callRendererFunction.";
            throw new A2uiValidationError(
                msg,
                details: [new A2uiErrorDetail(path, "INVALID_FUNCTION_CALL", msg, surfaceId)],
                code: "INVALID_FUNCTION_CALL",
                path: path,
                surfaceId: surfaceId,
                functionCallId: functionCallId);
        }

        if (!_catalogMap.TryGetValue(callCatId, out var catalog))
        {
            const string path = "/callRendererFunction/callFunction/catalogId";
            var available = string.Join(", ", _catalogs.Select(c => c.CatalogId));
            var msg = $"Function call '{functionCallId}' names catalog '{callCatId}', which isn't one of the active catalogs: {available}.";
            throw new A2uiValidationError(
                msg,
                details: [new A2uiErrorDetail(path, "INVALID_FUNCTION_CALL", msg, surfaceId)],
                code: "INVALID_FUNCTION_CALL",
                path: path,
                surfaceId: surfaceId,
                functionCallId: functionCallId);
        }

        var fn = catalog.GetFunction(fnName);
        if (fn is null)
        {
            const string path = "/callRendererFunction/callFunction/@call";
            var msg = $"Function call '{functionCallId}' names '{fnName}', which catalog '{catalog.CatalogId}' does not declare.";
            throw new A2uiValidationError(
                msg,
                details: [new A2uiErrorDetail(path, "INVALID_FUNCTION_CALL", msg, surfaceId)],
                code: "INVALID_FUNCTION_CALL",
                path: path,
                surfaceId: surfaceId,
                functionCallId: functionCallId);
        }

        if (fn is AgentFunction)
        {
            const string path = "/callRendererFunction/callFunction/@call";
            var msg = $"Function call '{functionCallId}' names '{fnName}' in catalog '{catalog.CatalogId}', which is an agent function and cannot be called on the renderer via callRendererFunction.";
            throw new A2uiValidationError(
                msg,
                details: [new A2uiErrorDetail(path, "INVALID_FUNCTION_CALL", msg, surfaceId)],
                code: "INVALID_FUNCTION_CALL",
                path: path,
                surfaceId: surfaceId,
                functionCallId: functionCallId);
        }

        var allowedCallers = fn.AllowedCallers;
        if (allowedCallers is not ("agentOnly" or "rendererOrAgent"))
        {
            const string path = "/callRendererFunction/callFunction/@call";
            var msg = $"Function call '{functionCallId}' names '{fnName}', which only the renderer may call (allowedCallers is {allowedCallers}).";
            throw new A2uiValidationError(
                msg,
                details: [new A2uiErrorDetail(path, "INVALID_FUNCTION_CALL", msg, surfaceId)],
                code: "INVALID_FUNCTION_CALL",
                path: path,
                surfaceId: surfaceId,
                functionCallId: functionCallId);
        }

        if (fn.RequiresUserActivation)
        {
            const string path = "/callRendererFunction/callFunction/@call";
            var msg = $"Function call '{functionCallId}' names '{fnName}', which requires a user activation, and a call from the agent has none.";
            throw new A2uiValidationError(
                msg,
                details: [new A2uiErrorDetail(path, "INVALID_FUNCTION_CALL", msg, surfaceId)],
                code: "INVALID_FUNCTION_CALL",
                path: path,
                surfaceId: surfaceId,
                functionCallId: functionCallId);
        }

        try
        {
            new PayloadValidator(catalog, ValidationConfig.Strict).ValidateFunction(fnName, fnArgs);
        }
        catch (A2uiValidationError ex)
        {
            const string callPath = "callRendererFunction.callFunction";
            var details = PayloadValidator.RebaseFunctionErrorDetails(ex, fnName, callPath, "INVALID_FUNCTION_CALL")
                .Select(d => new A2uiErrorDetail(
                    PayloadValidator.ToJsonPointer(d.Path),
                    "INVALID_FUNCTION_CALL",
                    d.Message,
                    surfaceId))
                .ToList();
            var firstPath = details.Count > 0 ? details[0].Path : "/callRendererFunction/callFunction";
            throw new A2uiValidationError(
                $"Function call '{functionCallId}' does not match the arguments of '{fnName}': {ex.Message}",
                details: details,
                code: "INVALID_FUNCTION_CALL",
                path: firstPath,
                surfaceId: surfaceId,
                functionCallId: functionCallId,
                innerException: ex);
        }

        var (homeCatalog, homeSurfaceId) = ResolveNestedCallHome(surfaceId, catalog, functionCallId);
        try
        {
            CheckNestedCalls(homeCatalog, homeSurfaceId, fnArgs, $"Function call '{functionCallId}'");
        }
        catch (A2uiValidationError ex)
        {
            throw new A2uiValidationError(
                ex.Message,
                details: ex.Details,
                code: "INVALID_FUNCTION_CALL",
                path: ex.Path ?? "/callRendererFunction/callFunction/args",
                surfaceId: surfaceId,
                functionCallId: functionCallId,
                innerException: ex);
        }
    }

    private (A2uiCatalog? Catalog, string? SurfaceId) ResolveNestedCallHome(
        string? surfaceId,
        A2uiCatalog callCatalog,
        string functionCallId)
    {
        if (surfaceId is null)
        {
            return (callCatalog, null);
        }

        if (_surfaces.TryGetValue(surfaceId, out var surface) && !_assumedSurfaces.Contains(surfaceId))
        {
            return (surface.DefaultCatalog, surfaceId);
        }

        if (_surfaceCatalogIds is not null && _surfaceCatalogIds.TryGetValue(surfaceId, out var mappedCatId))
        {
            if (!_catalogMap.TryGetValue(mappedCatId, out var mappedCat))
            {
                throw new A2uiValidationError(
                    $"Surface '{surfaceId}' uses catalog '{mappedCatId}', which isn't one of the active catalogs.",
                    code: "INVALID_FUNCTION_CALL",
                    surfaceId: surfaceId,
                    functionCallId: functionCallId);
            }

            return (mappedCat, surfaceId);
        }

        return (null, null);
    }

    private void CheckNestedCalls(
        A2uiCatalog? homeCatalog,
        string? homeSurfaceId,
        JsonNode? value,
        string subject)
    {
        if (value is JsonArray arr)
        {
            foreach (var item in arr)
            {
                CheckNestedCalls(homeCatalog, homeSurfaceId, item, subject);
            }

            return;
        }

        if (value is not JsonObject obj)
        {
            return;
        }

        try
        {
            PayloadValidator.ValidateReservedDirectives(obj.Select(kv => kv.Key), _protocolVersion);
        }
        catch (A2uiValidationError ex)
        {
            throw new A2uiValidationError(
                $"{subject} holds an argument the renderer can't resolve: {ex.Message}",
                details: ex.Details,
                innerException: ex);
        }

        if (obj.ContainsKey("@path"))
        {
            foreach (var kv in obj)
            {
                if (kv.Key != "@path")
                {
                    throw new A2uiValidationError(
                        $"{subject} holds a data binding with unrecognized field '{kv.Key}'; a binding holds only '@path'.");
                }
            }

            if (obj["@path"] is not JsonValue pv || !pv.TryGetValue<string>(out _))
            {
                throw new A2uiValidationError(
                    $"{subject} holds a data binding whose '@path' must be a string.");
            }

            return;
        }

        if (obj.TryGetPropertyValue("@call", out var callNode) &&
            callNode is JsonValue cv &&
            cv.TryGetValue<string>(out var fnName))
        {
            CheckNestedCall(homeCatalog, homeSurfaceId, obj, fnName, subject);
        }

        foreach (var kv in obj)
        {
            CheckNestedCalls(homeCatalog, homeSurfaceId, kv.Value, subject);
        }
    }

    private void CheckNestedCall(
        A2uiCatalog? homeCatalog,
        string? homeSurfaceId,
        JsonObject call,
        string fnName,
        string subject)
    {
        var where = $"{subject} holds a call to '{fnName}'";
        foreach (var kv in call)
        {
            if (kv.Key is not ("@call" or "catalogId" or "args"))
            {
                throw new A2uiValidationError($"{where} with unrecognized field '{kv.Key}'.");
            }
        }

        string? explicitCatId = null;
        if (call.ContainsKey("catalogId"))
        {
            if (call["catalogId"] is not JsonValue cidVal || !cidVal.TryGetValue<string>(out explicitCatId))
            {
                throw new A2uiValidationError($"{where} whose 'catalogId' must be a string.");
            }
        }

        JsonNode? nestedArgs = null;
        if (call.ContainsKey("args"))
        {
            if (call["args"] is not JsonObject argsObj)
            {
                throw new A2uiValidationError($"{where} whose 'args' must be an object.");
            }

            nestedArgs = argsObj;
        }

        if (PayloadValidator.IsSystemFunctionName(fnName))
        {
            if (call.ContainsKey("catalogId"))
            {
                throw new A2uiValidationError(
                    $"{where} that names a catalogId, but system functions belong to no catalog.");
            }

            try
            {
                PayloadValidator.ValidateSystemFunction(fnName, nestedArgs, _protocolVersion, ValidationConfig.Strict);
            }
            catch (A2uiValidationError ex)
            {
                throw new A2uiValidationError($"{where} that is invalid: {ex.Message}", details: ex.Details, innerException: ex);
            }

            if (fnName == "@index")
            {
                throw new A2uiValidationError(
                    $"{where}, but the renderer resolves the arguments outside any list template, where '@index' is unavailable.");
            }

            return;
        }

        List<A2uiCatalog> candidates;
        if (explicitCatId is not null)
        {
            if (!_catalogMap.TryGetValue(explicitCatId, out var explicitCat))
            {
                var available = string.Join(", ", _catalogs.Select(c => c.CatalogId));
                throw new A2uiValidationError(
                    $"{where} that names catalog '{explicitCatId}', which isn't one of the active catalogs: {available}.");
            }

            candidates = [explicitCat];
        }
        else if (homeCatalog is not null)
        {
            candidates = [homeCatalog];
        }
        else if (homeSurfaceId is not null)
        {
            throw new A2uiValidationError(
                $"{where} without a catalogId, and surface '{homeSurfaceId}' has no default catalog.");
        }
        else
        {
            candidates = _catalogs.Where(c => c.GetFunction(fnName) is not null).ToList();
            if (candidates.Count == 0)
            {
                candidates = [_catalogs[0]];
            }
        }

        var errors = new List<A2uiValidationError>();
        foreach (var candidate in candidates)
        {
            try
            {
                var targetFn = candidate.GetFunction(fnName);
                if (targetFn is not null)
                {
                    var allowedCallers = string.IsNullOrEmpty(targetFn.AllowedCallers)
                        ? "rendererOnly"
                        : targetFn.AllowedCallers;
                    if (allowedCallers is not ("agentOnly" or "rendererOrAgent"))
                    {
                        throw new A2uiValidationError(
                            $"{where} that the agent can't make: Function '{fnName}' cannot be called by agent (allowedCallers is {allowedCallers}).");
                    }

                    if (targetFn.RequiresUserActivation)
                    {
                        throw new A2uiValidationError(
                            $"{where} that the agent can't make: Function '{fnName}' requires a user activation, and a call from the agent has none.");
                    }
                }

                new PayloadValidator(candidate, ValidationConfig.Strict).ValidateFunction(fnName, nestedArgs);
                return;
            }
            catch (A2uiValidationError ex)
            {
                errors.Add(ex);
            }
        }

        throw errors[0];
    }

    private bool AssumesSurface(string surfaceId, JsonArray messages, int msgIndex)
    {
        if (_protocolVersion == A2uiVersion.V08)
        {
            return true;
        }

        if (!_assumesUnknownSurfaces)
        {
            return false;
        }

        for (var i = 0; i < msgIndex; i++)
        {
            if (messages[i] is JsonObject prev && ExtractSurfaceId(prev) == surfaceId)
            {
                return false;
            }
        }

        for (var i = msgIndex + 1; i < messages.Count; i++)
        {
            if (messages[i] is not JsonObject later)
            {
                continue;
            }

            if (ExtractSurfaceId(later) != surfaceId)
            {
                continue;
            }

            if (IsCreateSurfaceMessage(later))
            {
                return false;
            }

            if (later.ContainsKey("deleteSurface"))
            {
                break;
            }
        }

        return true;
    }

    private A2uiCatalog? ResolveCreateCatalog(string? catalogId, string? surfaceId = null)
    {
        if (string.IsNullOrEmpty(catalogId))
        {
            return _protocolVersion == A2uiVersion.V08 ? _catalogs[0] : null;
        }

        if (_catalogMap.TryGetValue(catalogId, out var cat))
        {
            return cat;
        }

        throw new A2uiValidationError(
            $"Catalog '{catalogId}' not found.",
            details: [new A2uiErrorDetail("/catalogId", "CATALOG_NOT_FOUND", $"Catalog '{catalogId}' not found.", surfaceId)],
            code: "CATALOG_NOT_FOUND",
            path: "/catalogId",
            surfaceId: surfaceId);
    }

    private void AssumeSurfaceExists(string surfaceId, JsonArray messages, int msgIndex)
    {
        List<A2uiCatalog> candidates;
        var updates = CollectSurfaceUpdates(surfaceId, messages, msgIndex);
        if (_surfaceCatalogIds is not null && _surfaceCatalogIds.TryGetValue(surfaceId, out var mapped))
        {
            if (!_catalogMap.TryGetValue(mapped, out var mappedCatalog))
            {
                throw new A2uiValidationError(
                    $"Catalog '{mapped}' not found for surface '{surfaceId}'.",
                    details: [new A2uiErrorDetail("/catalogId", "CATALOG_NOT_FOUND", $"Catalog '{mapped}' not found.", surfaceId)],
                    code: "CATALOG_NOT_FOUND",
                    path: "/catalogId",
                    surfaceId: surfaceId);
            }

            candidates = [mappedCatalog];
        }
        else if (_catalogs.Count == 1)
        {
            candidates = [_catalogs[0]];
        }
        else
        {
            var componentTypes = ExtractUpdateComponentTypes(updates);
            candidates = _catalogs
                .Where(c => componentTypes.All(t => c.Components.ContainsKey(t)))
                .ToList();
            if (candidates.Count == 0)
            {
                candidates = [_catalogs[0]];
            }
        }

        A2uiCatalog chosen = candidates[0];
        if (candidates.Count > 1)
        {
            var saved = CaptureSnapshot();
            A2uiValidationError? firstError = null;
            var found = false;
            foreach (var candidate in candidates)
            {
                RestoreSnapshot(saved);
                _surfaces[surfaceId] = new SurfaceState(
                    id: surfaceId,
                    defaultCatalog: candidate,
                    availableCatalogs: _catalogMap,
                    protocolVersion: _protocolVersion);
                _assumedSurfaces.Add(surfaceId);

                try
                {
                    var tmpTouched = new List<string>();
                    var tmpCreatedOnly = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var upd in updates)
                    {
                        ProcessSingleMessage(upd, config: null, tmpTouched, tmpCreatedOnly);
                    }

                    chosen = candidate;
                    found = true;
                    break;
                }
                catch (A2uiValidationError ex)
                {
                    firstError ??= ex;
                }
            }

            RestoreSnapshot(saved);
            if (!found && firstError is not null)
            {
                throw firstError;
            }
        }

        _surfaces[surfaceId] = new SurfaceState(
            id: surfaceId,
            defaultCatalog: chosen,
            availableCatalogs: _catalogMap,
            protocolVersion: _protocolVersion);
        _assumedSurfaces.Add(surfaceId);
        if (_protocolVersion == A2uiVersion.V08)
        {
            _pending[surfaceId] = [];
        }
    }

    private static List<JsonObject> CollectSurfaceUpdates(string surfaceId, JsonArray messages, int msgIndex)
    {
        var updates = new List<JsonObject>();
        for (var i = msgIndex; i < messages.Count; i++)
        {
            if (messages[i] is not JsonObject msg)
            {
                continue;
            }

            if (ExtractSurfaceId(msg) != surfaceId)
            {
                continue;
            }

            if (updates.Count > 0 && (IsCreateSurfaceMessage(msg) || msg.ContainsKey("deleteSurface")))
            {
                break;
            }

            updates.Add(msg);
        }

        return updates;
    }

    private static HashSet<string> ExtractUpdateComponentTypes(IEnumerable<JsonObject> updates)
    {
        var types = new HashSet<string>(StringComparer.Ordinal);
        foreach (var msg in updates)
        {
            foreach (var action in new[] { "createSurface", "updateComponents", "surfaceUpdate" })
            {
                if (msg[action] is not JsonObject body || body["components"] is not JsonArray comps)
                {
                    continue;
                }

                foreach (var item in comps)
                {
                    if (item is not JsonObject comp ||
                        comp.ContainsKey("@catalogId") ||
                        comp.ContainsKey("catalogId"))
                    {
                        continue;
                    }

                    if (comp["component"] is JsonValue sv && sv.TryGetValue<string>(out var compType))
                    {
                        types.Add(compType);
                    }
                    else if (comp["component"] is JsonObject obj)
                    {
                        foreach (var kv in obj)
                        {
                            types.Add(kv.Key);
                        }
                    }
                }
            }
        }

        return types;
    }

    private static string? ExtractSurfaceId(JsonObject msg)
    {
        foreach (var action in new[] { "createSurface", "updateComponents", "updateDataModel", "deleteSurface", "beginRendering", "surfaceUpdate", "dataModelUpdate", "callRendererFunction" })
        {
            if (msg[action] is JsonObject body &&
                body["surfaceId"] is JsonValue sv &&
                sv.TryGetValue<string>(out var sid))
            {
                return sid;
            }
        }

        return null;
    }

    private static bool IsCreateSurfaceMessage(JsonObject msg) =>
        msg.ContainsKey("createSurface") || msg.ContainsKey("beginRendering");

    private static void RecordTouched(List<string> touched, string surfaceId)
    {
        if (!touched.Contains(surfaceId, StringComparer.Ordinal))
        {
            touched.Add(surfaceId);
        }
    }

    private static void ValidateV08DataModelContents(JsonArray contents, string basePath, bool allowValueMap = true)
    {
        for (var i = 0; i < contents.Count; i++)
        {
            var itemPath = $"{basePath}.{i}";
            if (contents[i] is not JsonObject entry)
            {
                throw new A2uiValidationError(
                    $"{itemPath}: Expected object",
                    details: [new A2uiErrorDetail(itemPath, "type_mismatch", "Expected object")]);
            }

            if (!entry.TryGetPropertyValue("key", out var keyNode) || keyNode is null)
            {
                var keyPath = $"{itemPath}.key";
                throw new A2uiValidationError(
                    $"{keyPath}: 'key' is a required property (Field required)",
                    details: [new A2uiErrorDetail(keyPath, "missing_field", "'key' is a required property")]);
            }

            if (keyNode is not JsonValue kv || !kv.TryGetValue<string>(out _))
            {
                var keyPath = $"{itemPath}.key";
                throw new A2uiValidationError(
                    $"{keyPath}: Expected string",
                    details: [new A2uiErrorDetail(keyPath, "type_mismatch", "Expected string")]);
            }

            foreach (var prop in entry)
            {
                if (prop.Key == "key")
                {
                    continue;
                }

                if (prop.Key == "valueString")
                {
                    if (prop.Value is not null && (prop.Value is not JsonValue sv || !sv.TryGetValue<string>(out _)))
                    {
                        var propPath = $"{itemPath}.valueString";
                        throw new A2uiValidationError(
                            $"{propPath}: Expected string",
                            details: [new A2uiErrorDetail(propPath, "type_mismatch", "Expected string")]);
                    }
                }
                else if (prop.Key == "valueNumber")
                {
                    if (prop.Value is not null &&
                        (prop.Value is not JsonValue nv || nv.GetValueKind() != System.Text.Json.JsonValueKind.Number))
                    {
                        var propPath = $"{itemPath}.valueNumber";
                        throw new A2uiValidationError(
                            $"{propPath}: Expected number",
                            details: [new A2uiErrorDetail(propPath, "type_mismatch", "Expected number")]);
                    }
                }
                else if (prop.Key == "valueBoolean")
                {
                    if (prop.Value is not null && (prop.Value is not JsonValue bv || !bv.TryGetValue<bool>(out _)))
                    {
                        var propPath = $"{itemPath}.valueBoolean";
                        throw new A2uiValidationError(
                            $"{propPath}: Expected boolean",
                            details: [new A2uiErrorDetail(propPath, "type_mismatch", "Expected boolean")]);
                    }
                }
                else if (allowValueMap && prop.Key == "valueMap")
                {
                    if (prop.Value is not null)
                    {
                        if (prop.Value is not JsonArray mapArr)
                        {
                            var propPath = $"{itemPath}.valueMap";
                            throw new A2uiValidationError(
                                $"{propPath}: Expected array",
                                details: [new A2uiErrorDetail(propPath, "type_mismatch", "Expected array")]);
                        }

                        ValidateV08DataModelContents(mapArr, $"{itemPath}.valueMap", allowValueMap: false);
                    }
                }
                else
                {
                    var extraPath = $"{itemPath}.{prop.Key}";
                    throw new A2uiValidationError(
                        $"{extraPath}: Additional properties are not allowed ('{prop.Key}' was unexpected)",
                        details: [new A2uiErrorDetail(extraPath, "extra_field", $"Additional properties are not allowed ('{prop.Key}' was unexpected)")]);
                }
            }
        }
    }

    private static JsonObject ParseV08DataModelContents(JsonArray contents)
    {
        var result = new JsonObject();
        foreach (var item in contents)
        {
            if (item is not JsonObject entry ||
                entry["key"] is not JsonValue kv ||
                !kv.TryGetValue<string>(out var key))
            {
                continue;
            }

            if (entry.TryGetPropertyValue("valueString", out var vs) && vs is not null)
            {
                result[key] = vs.DeepClone();
            }
            else if (entry.TryGetPropertyValue("valueNumber", out var vn) && vn is not null)
            {
                result[key] = vn.DeepClone();
            }
            else if (entry.TryGetPropertyValue("valueBoolean", out var vb) && vb is not null)
            {
                result[key] = vb.DeepClone();
            }
            else if (entry["valueMap"] is JsonArray vm)
            {
                result[key] = ParseV08DataModelContents(vm);
            }
        }

        return result;
    }

    private sealed class PayloadValidationState(
        IReadOnlyList<A2uiCatalog> catalogs,
        IReadOnlyDictionary<string, string>? surfaceCatalogIds)
        : RendererState(catalogs, assumesUnknownSurfaces: true, surfaceCatalogIds: surfaceCatalogIds);
}
