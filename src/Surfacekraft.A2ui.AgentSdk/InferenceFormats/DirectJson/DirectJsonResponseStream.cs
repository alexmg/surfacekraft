using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;

/// <summary>
/// Incrementally parses streaming Direct JSON responses and emits text and A2UI message parts.
/// </summary>
public sealed partial class DirectJsonResponseStream : ResponseStream
{
    private static readonly Dictionary<string, string> GrowingFields = new(StringComparer.Ordinal)
    {
        ["updateComponents"] = "components",
        ["surfaceUpdate"] = "components",
        ["updateDataModel"] = "value",
        ["dataModelUpdate"] = "contents",
    };

    [GeneratedRegex(@"^\s*(?:```[a-zA-Z-]*\s*|`+\s*)?$", RegexOptions.Compiled)]
    private static partial Regex LeadingFenceFullRegex();

    [GeneratedRegex(@"^\s*(?:```[a-zA-Z-]*|`+)?\s*$", RegexOptions.Compiled)]
    private static partial Regex TrailingFenceFullRegex();

    [GeneratedRegex(@"`+\z", RegexOptions.Compiled)]
    private static partial Regex TrailingBackticksRegex();

    [GeneratedRegex(@"^<a2ui-json(?:\s[^>]*)?>", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex MatchOpenTagStartRegex();

    private sealed class GrowingState
    {
        public required string Key { get; init; }
        public required string Field { get; init; }
        public required string Rest { get; init; }
        public required JsonObject Model { get; set; }
        public int Count { get; set; }
        public string? LastJson { get; set; }
        public HashSet<string> Ids { get; set; } = new(StringComparer.Ordinal);
        public string? LastId { get; set; }
        public JsonNode? Value { get; set; }
    }

    private readonly DirectJsonParser _parser;
    private readonly RendererState _state;
    private readonly bool _wrapped;
    private readonly bool _continues;
    private readonly bool _buffersComponents;
    private readonly IReadOnlySet<string> _wholeItemKeys;
    private readonly TextRun _text = new();

    private bool _closed;
    private string _held = "";
    private string _heldBackticks = "";
    private bool _stripCloseBackticks;
    private bool _inBlock;
    private string _block = "";
    private DirectJsonBlocks.BlockScanner _scanner = new(0);
    private PartialReadCache _readCache = new();
    private int? _readStart;
    private int _done;
    private GrowingState? _growing;
    private bool _stalled;
    private bool _rejected;
    private readonly HashSet<string> _touched = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new <see cref="DirectJsonResponseStream"/> for incremental Direct JSON parsing.
    /// </summary>
    /// <param name="catalogs">The catalogs used to validate streamed messages.</param>
    /// <param name="state">Optional existing renderer state to update incrementally.</param>
    /// <param name="wrapped"><c>true</c> if chunks contain <c>&lt;a2ui-json&gt;</c> tags; <c>false</c> for raw JSON input.</param>
    /// <param name="afterRejectedBlock">Error handling mode after a rejected block (<c>"end"</c> or <c>"continue"</c>).</param>
    /// <param name="progressiveKeys">Optional property keys whose string values may be emitted progressively before closing quotes.</param>
    /// <param name="bufferIncompleteComponents"><c>true</c> to buffer incomplete component objects until closed.</param>
    public DirectJsonResponseStream(
        IEnumerable<A2uiCatalog> catalogs,
        RendererState? state = null,
        bool wrapped = true,
        string afterRejectedBlock = "end",
        IEnumerable<string>? progressiveKeys = null,
        bool bufferIncompleteComponents = false)
    {
        var checkedCatalogs = CatalogHelpers.CheckCatalogs(catalogs);
        _parser = new DirectJsonParser(checkedCatalogs, progressiveKeys, bufferIncompleteComponents);
        _state = state ?? new RendererState(checkedCatalogs);
        _wrapped = wrapped;
        _continues = afterRejectedBlock == "continue";
        _buffersComponents = bufferIncompleteComponents ||
            A2uiVersionExtensions.IsAtLeastVersion(checkedCatalogs[0].Version.CanonicalValue(), "1.0");
        _wholeItemKeys = _buffersComponents
            ? new HashSet<string>(StringComparer.Ordinal) { "components" }
            : new HashSet<string>(StringComparer.Ordinal);
        _inBlock = !wrapped;
        ResetBlock();
    }

    /// <summary>
    /// Gets the renderer state updated by this stream.
    /// </summary>
    public override RendererState? State => _state;

    /// <summary>
    /// Gets a value indicating whether the stream is currently open and inside a Direct JSON block.
    /// </summary>
    public override bool IsInBlock => !_closed && _inBlock;

    private void ResetBlock()
    {
        _block = "";
        _scanner = new DirectJsonBlocks.BlockScanner(0);
        _readCache = new PartialReadCache();
        _readStart = null;
        _done = 0;
        _growing = null;
        _stalled = false;
        _rejected = false;
        _touched.Clear();
    }

    /// <summary>
    /// Appends the next response chunk and returns any newly ready text, A2UI, or error stream parts.
    /// </summary>
    /// <param name="chunk">The incoming text chunk.</param>
    /// <returns>The stream parts produced from <paramref name="chunk"/>.</returns>
    public override IReadOnlyList<StreamPart> Append(string chunk)
    {
        if (_closed)
            throw new InvalidOperationException("The response stream is closed.");

        var parts = new List<StreamPart>();
        try
        {
            FeedCore(chunk, parts);
        }
        catch (Exception ex)
        {
            Fail(ex, parts);
            throw;
        }
        return parts;
    }

    /// <summary>
    /// Flushes any remaining buffered content, validates final surface topology, and closes the stream.
    /// </summary>
    /// <returns>Any remaining stream parts produced during finalization.</returns>
    public override IReadOnlyList<StreamPart> FinalizeStream()
    {
        if (_closed)
            return [];
        _closed = true;

        var parts = new List<StreamPart>();
        try
        {
            if (!_wrapped)
            {
                if (!_rejected)
                    ReadBlock(parts, () => FinishBlock(parts, _block.Length));
                return parts;
            }
            if (_inBlock)
            {
                if (!_rejected)
                    ReadBlock(parts, RaiseUnclosed);
                return parts;
            }
        }
        catch (Exception ex)
        {
            Fail(ex, parts);
            throw;
        }

        if (_heldBackticks.Length > 0)
        {
            _text.Emit(parts, _heldBackticks);
            _heldBackticks = "";
        }
        if (_held.Length > 0)
        {
            _text.Emit(parts, _held);
            _held = "";
        }
        return parts;
    }

    private static void RaiseUnclosed() =>
        throw new A2uiCompilationParseError(
            $"The response ended inside an {DirectJsonBlocks.OpenTag} block, before its {DirectJsonBlocks.CloseTag} tag.");

    private void Fail(Exception error, List<StreamPart> parts)
    {
        _closed = true;
        _state.MarkChecked(_touched);
        if (error is A2uiError ae)
            ae.PartialResults = parts.Where(p => p is not ErrorPart).Cast<object>().ToList();
    }

    private void ReadBlock(List<StreamPart> parts, Action step)
    {
        try
        {
            step();
        }
        catch (A2uiError ex) when (_continues)
        {
            parts.Add(new ErrorPart(ex));
            _state.MarkChecked(_touched);
            _rejected = true;
        }
    }

    private void EndBlock()
    {
        _inBlock = !_wrapped;
        ResetBlock();
    }

    private void FeedCore(string chunk, List<StreamPart> parts)
    {
        if (!_wrapped)
        {
            _block += chunk;
            if (!_rejected)
                ReadBlock(parts, () => EmitReady(parts, _block.Length));
            return;
        }

        var inputStr = _held + chunk;
        _held = "";

        if (_stripCloseBackticks)
        {
            if (inputStr.StartsWith('`'))
                inputStr = inputStr.TrimStart('`');
            if (inputStr.Length > 0)
                _stripCloseBackticks = false;
        }

        if (!_inBlock && _heldBackticks.Length > 0 && inputStr.Length > 0)
        {
            var isOpenTag = MatchOpenTagStartRegex().IsMatch(inputStr) ||
                DirectJsonBlocks.OpenTagStartRegex.IsMatch(inputStr) ||
                (inputStr.StartsWith('<') && "<a2ui-json".StartsWith(inputStr, StringComparison.OrdinalIgnoreCase));
            if (isOpenTag)
            {
                _heldBackticks = "";
            }
            else
            {
                inputStr = _heldBackticks + inputStr;
                _heldBackticks = "";
            }
        }

        while (inputStr.Length > 0)
        {
            if (_inBlock)
            {
                _block += inputStr;
                inputStr = "";
                var (closeStart, readableEnd) = _scanner.Scan(_block);
                if (!closeStart.HasValue)
                {
                    if (!_rejected)
                        ReadBlock(parts, () => EmitReady(parts, readableEnd));
                    break;
                }

                var closeMatch = DirectJsonBlocks.CloseTagRegex.Match(_block, closeStart.Value);
                inputStr = _block[(closeMatch.Index + closeMatch.Length)..];
                if (inputStr.StartsWith('`'))
                    inputStr = inputStr.TrimStart('`');
                else if (inputStr.Length == 0)
                    _stripCloseBackticks = true;

                if (!_rejected)
                {
                    var end = closeStart.Value;
                    ReadBlock(parts, () => FinishBlock(parts, end));
                }
                EndBlock();
                continue;
            }

            var openMatch = DirectJsonBlocks.OpenTagRegex.Match(inputStr);
            if (openMatch.Success)
            {
                var textBefore = inputStr[..openMatch.Index];
                if (textBefore.EndsWith('`'))
                    textBefore = textBefore.TrimEnd('`');
                _text.Emit(parts, textBefore);
                _text.Reset();
                _heldBackticks = "";
                _inBlock = true;
                inputStr = inputStr[(openMatch.Index + openMatch.Length)..];
                continue;
            }

            var hold = DirectJsonBlocks.PossibleTagStart(inputStr);
            if (hold < inputStr.Length)
            {
                while (hold > 0 && inputStr[hold - 1] == '`')
                    hold--;
            }

            var textToEmit = inputStr[..hold];
            _held = inputStr[hold..];
            inputStr = "";
            if (_held.Length == 0)
            {
                var m = TrailingBackticksRegex().Match(textToEmit);
                if (m.Success)
                {
                    _heldBackticks = m.Value;
                    textToEmit = textToEmit[..m.Index];
                }
            }
            _text.Emit(parts, textToEmit);
        }
    }

    private List<(JsonNode? Envelope, bool Closed)>? Read(int end)
    {
        var start = DirectJsonBlocks.PayloadStart(_block, end);
        if (!start.HasValue)
            return null;
        if (start.Value != _readStart)
        {
            _readStart = start.Value;
            _readCache = new PartialReadCache();
        }
        return DirectJsonJsonReader.ReadPartialMessageItems(
            _block,
            _parser.ProgressiveKeys,
            _wholeItemKeys,
            _readCache,
            start.Value,
            DirectJsonBlocks.TrailingFenceStart(_block, start.Value, end));
    }

    private void EmitReady(List<StreamPart> parts, int end)
    {
        var envelopes = Read(end);
        if (envelopes is null || envelopes.Count == 0)
            return;

        var ready = new List<JsonObject>();
        try
        {
            ApplyReady(envelopes, ready);
        }
        finally
        {
            if (ready.Count > 0)
                parts.Add(new A2uiPart(ready));
        }
    }

    private void ApplyReady(List<(JsonNode? Envelope, bool Closed)> envelopes, List<JsonObject> ready)
    {
        for (int index = _done; index < envelopes.Count; index++)
        {
            if (_stalled)
                break;
            var (envNode, closed) = envelopes[index];
            if (envNode is not JsonObject envelope)
                break;
            if (!closed && !MayGrow(envelope))
                break;

            JsonObject? model;
            try
            {
                model = Check(envelope, closed);
            }
            catch (A2uiError)
            {
                if (_buffersComponents && HasClosedComponents(envelope))
                    throw;
                _stalled = closed;
                break;
            }
            catch
            {
                break;
            }

            if (model is not null)
                ready.Add(model);
            if (!closed)
                break;
            _done = index + 1;
            _growing = null;
        }
    }

    private void FinishBlock(List<StreamPart> parts, int end)
    {
        var messages = FinalMessages(end);
        var ready = new List<JsonObject>();
        _state.RunInTransaction(() =>
        {
            for (int i = _done; i < messages.Count; i++)
            {
                var model = Check(messages[i], closed: true);
                if (model is not null)
                    ready.Add(model);
                _growing = null;
            }
            _state.CheckTopology(_touched);
        });
        if (ready.Count > 0)
            parts.Add(new A2uiPart(ready));
    }

    private List<JsonObject> FinalMessages(int end)
    {
        var start = DirectJsonBlocks.PayloadStart(_block, end);
        if (start.HasValue)
        {
            var stop = DirectJsonBlocks.TrailingFenceStart(_block, start.Value, end);
            if (LeadingFenceFullRegex().IsMatch(_block[..start.Value]) &&
                TrailingFenceFullRegex().IsMatch(_block[stop..end]))
            {
                var envelopes = Read(end);
                if (envelopes is not null &&
                    envelopes.Count > 0 &&
                    _readCache.Complete &&
                    envelopes.All(e => e.Closed && e.Envelope is JsonObject))
                {
                    return envelopes.Select(e => (JsonObject)e.Envelope!.DeepClone()).ToList();
                }
            }
        }
        return MessageHelpers.ToMessageDicts(_parser.Compile(_block[..end], isFinal: true));
    }

    private JsonObject? Check(JsonObject envelope, bool closed)
    {
        var growing = _growing;
        if (growing is not null)
        {
            var rest = RestJson(envelope, growing.Key, growing.Field);
            if (rest == growing.Rest)
            {
                return growing.Field == "components"
                    ? CheckAdded(growing, envelope)
                    : CheckGrown(growing, envelope, closed);
            }
        }

        ApplyEnvelope(envelope);
        var model = MessageHelpers.ToMessageModels([envelope])[0];
        _growing = null;
        var key = GrowingKey(envelope);
        if (!closed && key is not null)
        {
            var field = GrowingFields[key];
            if (envelope[key] is JsonObject body)
            {
                var rest = RestJson(envelope, key, field);
                if (rest is not null)
                {
                    var newGrowing = new GrowingState
                    {
                        Key = key,
                        Field = field,
                        Rest = rest,
                        Model = model,
                    };
                    if (field == "components" && body[field] is JsonArray comps)
                    {
                        newGrowing.Count = comps.Count;
                        if (comps.Count > 0)
                        {
                            newGrowing.LastJson = CanonicalJson(comps[^1]);
                            newGrowing.LastId = ComponentId(comps[^1]);
                        }
                        foreach (var c in comps)
                        {
                            if (ComponentId(c) is { } cid)
                                newGrowing.Ids.Add(cid);
                        }
                    }
                    else
                    {
                        newGrowing.Value = body[field]?.DeepClone();
                    }
                    _growing = newGrowing;
                }
            }
        }
        return model;
    }

    private JsonObject? CheckAdded(GrowingState growing, JsonObject envelope)
    {
        var body = (JsonObject)envelope[growing.Key]!;
        var components = (JsonArray)body["components"]!;
        var kept = Math.Min(growing.Count, components.Count);
        var earlier = new HashSet<string>(growing.Ids, StringComparer.Ordinal);
        if (kept > 0 && CanonicalJson(components[kept - 1]) != growing.LastJson)
        {
            kept--;
            if (growing.LastId is not null)
                earlier.Remove(growing.LastId);
        }

        if (kept == components.Count)
            return null;

        var added = new JsonArray();
        for (int i = kept; i < components.Count; i++)
        {
            var comp = components[i];
            if (ComponentId(comp) is { } cid && earlier.Contains(cid))
            {
                throw new A2uiIntegrityError($"Duplicate component ID '{cid}' in update payload.");
            }
            added.Add(comp?.DeepClone());
        }

        var delta = (JsonObject)envelope.DeepClone();
        var deltaBody = (JsonObject)delta[growing.Key]!;
        deltaBody["components"] = added;

        ApplyEnvelope(delta);
        var deltaModel = MessageHelpers.ToMessageModels([delta])[0];

        var combinedModel = (JsonObject)deltaModel.DeepClone();
        var combinedBody = (JsonObject)combinedModel[growing.Key]!;
        var heldComps = (JsonArray)((JsonObject)growing.Model[growing.Key]!)["components"]!;
        var mergedComps = new JsonArray();
        for (int i = 0; i < kept && i < heldComps.Count; i++)
            mergedComps.Add(heldComps[i]?.DeepClone());
        foreach (var ac in ((JsonArray)deltaModel[growing.Key]!["components"]!))
            mergedComps.Add(ac?.DeepClone());
        combinedBody["components"] = mergedComps;

        growing.Model = combinedModel;
        growing.Count = components.Count;
        growing.LastJson = CanonicalJson(components[^1]);
        growing.LastId = ComponentId(components[^1]);
        growing.Ids = new HashSet<string>(earlier, StringComparer.Ordinal);
        foreach (var c in added)
        {
            if (ComponentId(c) is { } cid)
                growing.Ids.Add(cid);
        }
        return combinedModel;
    }

    private JsonObject? CheckGrown(GrowingState growing, JsonObject envelope, bool closed)
    {
        var value = envelope[growing.Key]?[growing.Field];
        if (closed)
            ApplyEnvelope(envelope);
        if (SameJson(value, growing.Value))
            return null;

        JsonObject model;
        if (growing.Field == "value")
        {
            model = (JsonObject)growing.Model.DeepClone();
            var body = (JsonObject)model[growing.Key]!;
            body["value"] = value?.DeepClone();
        }
        else
        {
            model = MessageHelpers.ToMessageModels([envelope])[0];
        }

        growing.Model = model;
        growing.Value = value?.DeepClone();
        return model;
    }

    private void ApplyEnvelope(JsonObject envelope)
    {
        foreach (var sid in _state.Apply([envelope]))
            _touched.Add(sid);
    }

    private static string? GrowingKey(JsonObject envelope)
    {
        foreach (var key in GrowingFields.Keys)
        {
            if (envelope.ContainsKey(key))
                return key;
        }
        return null;
    }

    private static bool MayGrow(JsonObject envelope)
    {
        var key = GrowingKey(envelope);
        if (key is null)
            return false;
        if (envelope[key] is not JsonObject body || !body.ContainsKey(GrowingFields[key]))
            return false;
        var field = GrowingFields[key];
        if (field != "components")
            return true;
        return body[field] is JsonArray arr && arr.Count > 0;
    }

    private static string? RestJson(JsonObject envelope, string key, string field)
    {
        if (envelope[key] is not JsonObject body || !body.ContainsKey(field))
            return null;
        if (field == "components" && body[field] is not JsonArray)
            return null;
        var copy = (JsonObject)envelope.DeepClone();
        if (copy[key] is JsonObject copyBody)
            copyBody.Remove(field);
        return CanonicalJson(copy);
    }

    private static string? ComponentId(JsonNode? component) =>
        component is JsonObject obj && obj["id"] is JsonValue v && v.TryGetValue<string>(out var s)
            ? s
            : null;

    private static bool HasClosedComponents(JsonObject envelope) =>
        envelope["version"] is JsonValue v && v.TryGetValue<string>(out _) &&
        envelope["updateComponents"] is JsonObject uc &&
        uc["surfaceId"] is JsonValue sid && sid.TryGetValue<string>(out _) &&
        uc["components"] is JsonArray comps && comps.Count > 0;

    private static bool SameJson(JsonNode? a, JsonNode? b)
    {
        if (ReferenceEquals(a, b))
            return true;
        if (a is null || b is null)
            return false;
        return CanonicalJson(a) == CanonicalJson(b);
    }

    private static string CanonicalJson(JsonNode? node)
    {
        if (node is null)
            return "null";
        if (node is JsonObject obj)
        {
            var props = obj.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => $"{JsonValue.Create(kv.Key)!.ToJsonString()}:{CanonicalJson(kv.Value)}");
            return "{" + string.Join(",", props) + "}";
        }
        if (node is JsonArray arr)
        {
            return "[" + string.Join(",", arr.Select(CanonicalJson)) + "]";
        }
        return node.ToJsonString();
    }
}
