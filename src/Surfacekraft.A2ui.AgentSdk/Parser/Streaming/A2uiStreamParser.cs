using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// Abstract streaming parser for A2UI JSON payloads.
/// Buffers incoming text chunks and yields <see cref="ResponsePart"/> objects
/// as complete A2UI messages are detected.
/// Use <see cref="Create"/> to obtain a version-appropriate instance.
/// </summary>
public abstract class A2uiStreamParser
{
    // Text buffer (pre-tag and inter-block content)
    private string _buffer = "";

    // JSON character-level parsing state
    /// <summary>Accumulates unparsed or partial JSON characters for the active block.</summary>
    protected string JsonBuffer = "";
    private readonly List<(char Type, int Index)> _braceStack = [];
    private int _braceCount;
    /// <summary>Indicates whether the parser is currently inside the top-level JSON message array.</summary>
    protected bool InTopLevelList;
    private bool _inString;
    private bool _stringEscaped;

    // Component state
    /// <summary>Maps component IDs seen in the current surface to their latest JSON definitions.</summary>
    protected readonly Dictionary<string, JsonObject> SeenComponents = new(StringComparer.Ordinal);

    // Data model tracking
    /// <summary>Tracks data model entries already yielded to the consumer.</summary>
    protected readonly Dictionary<string, object?> YieldedDataModel = new(StringComparer.Ordinal);
    private readonly HashSet<string> _deletedSurfaces = new(StringComparer.Ordinal);

    // Yielded component tracking
    /// <summary>Tracks component IDs already yielded per surface ID.</summary>
    protected readonly Dictionary<string, HashSet<string>> YieldedIds = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Surface, string Cid), string> _yieldedContents = [];

    // Root and surface state
    private readonly Dictionary<string, string> _rootIds = new(StringComparer.Ordinal);
    /// <summary>Default root component ID assumed for the active protocol version (for example, <c>"root"</c> in v0.9).</summary>
    protected string? DefaultRootId;
    private string? _unboundRootId;
    private string? _surfaceId;

    // Message type tracking
    /// <summary>Tracks A2UI message types detected within the current JSON block.</summary>
    protected readonly List<string> MsgTypes = [];
    /// <summary>Gets or sets the currently active component message type.</summary>
    protected string? ActiveMsgType;

    // Pending messages (buffered until start message arrives)
    /// <summary>Buffers outgoing messages per surface until the surface start message has been emitted.</summary>
    protected readonly Dictionary<string, List<JsonObject>> PendingMessages = new(StringComparer.Ordinal);
    /// <summary>Holds a buffered start-of-surface message awaiting root availability.</summary>
    protected JsonObject? BufferedStartMessage;
    /// <summary>Tracks surface IDs whose start message has already been yielded.</summary>
    protected readonly HashSet<string> YieldedStartMessages = new(StringComparer.Ordinal);

    // Block and stream state
    /// <summary>Indicates whether at least one valid JSON object was parsed in the current block.</summary>
    protected bool FoundValidJsonInBlock;
    private bool _foundDelimiter;
    /// <summary>Indicates whether component topology changed during chunk processing and reachable nodes should be re-emitted.</summary>
    protected bool TopologyDirty;

    // Catalog-derived info
    /// <summary>Protocol version of the configured catalog.</summary>
    protected readonly A2uiVersion CatalogVersion;
    /// <summary>Optional schema and topology validator for yielded messages.</summary>
    protected readonly A2uiValidator? Validator;
    /// <summary>Maps component types to their single and list child reference field names.</summary>
    protected readonly IReadOnlyDictionary<string, (HashSet<string> Single, HashSet<string> List)> RefFieldsMap;
    /// <summary>Maps component types to their required property names.</summary>
    protected readonly IReadOnlyDictionary<string, HashSet<string>> RequiredFieldsMap;
    /// <summary>Set of JSON string property names eligible for incremental partial-string emission.</summary>
    protected readonly HashSet<string> CuttableKeySet = new(StringComparer.Ordinal);
    /// <summary>Indicates whether synthetic placeholder components can be emitted for forward child references.</summary>
    protected readonly bool CanUsePlaceholder;

    /// <summary>Initializes streaming state and catalog metadata for the specified <paramref name="catalog"/>.</summary>
    protected A2uiStreamParser(A2uiCatalog? catalog, bool disableValidation = false)
    {
        CatalogVersion = catalog?.Version ?? A2uiVersion.V08;

        RefFieldsMap = catalog is not null
            ? ComponentTopologyHelpers.ExtractComponentRefFields(catalog)
            : new Dictionary<string, (HashSet<string> Single, HashSet<string> List)>();

        RequiredFieldsMap = catalog is not null
            ? ComponentTopologyHelpers.ExtractComponentRequiredFields(catalog)
            : new Dictionary<string, HashSet<string>>();

        Validator = (catalog is not null && !disableValidation) ? new A2uiValidator(catalog) : null;

        var compsObj = catalog?.CatalogSchema["components"] as JsonObject;
        CanUsePlaceholder = compsObj is null || compsObj.Count == 0 || compsObj.ContainsKey("Row");

        foreach (var key in CuttableKeys.Defaults)
        {
            CuttableKeySet.Add(key);
        }

        if (catalog?.CustomCuttableKeys is { Count: > 0 } customCuttableKeys)
        {
            foreach (var key in customCuttableKeys)
            {
                if (!string.IsNullOrWhiteSpace(key))
                {
                    CuttableKeySet.Add(key);
                }
            }
        }
    }

    /// <summary>
    /// Creates a version-appropriate streaming parser for the given catalog.
    /// </summary>
    public static A2uiStreamParser Create(A2uiCatalog? catalog, bool disableValidation = false)
    {
        if (catalog?.Version is A2uiVersion.V09 or A2uiVersion.V091 or A2uiVersion.V10)
            return new A2uiStreamParserV09(catalog, disableValidation);
        return new A2uiStreamParserV08(catalog);
    }

    /// <summary>Gets or sets the active surface identifier detected in the stream.</summary>
    protected string? SurfaceId
    {
        get => _surfaceId;
        set
        {
            _surfaceId = value;
            if (value is not null && _unboundRootId is not null)
            {
                _rootIds[value] = _unboundRootId;
                _unboundRootId = null;
            }
        }
    }

    /// <summary>Gets or sets the root component identifier for the active surface.</summary>
    protected string? RootId
    {
        get
        {
            if (_surfaceId is not null)
                return _rootIds.TryGetValue(_surfaceId, out var val) ? val : DefaultRootId;
            return _unboundRootId ?? DefaultRootId;
        }
        set
        {
            if (_surfaceId is not null)
            {
                if (value is not null)
                    _rootIds[_surfaceId] = value;
                else
                    _rootIds.Remove(_surfaceId);
            }
            else
            {
                _unboundRootId = value;
            }
        }
    }

    /// <summary>Gets the component payload template used when synthesizing loading placeholders.</summary>
    protected abstract JsonObject PlaceholderComponent { get; }
    /// <summary>Gets the protocol message key used for data model updates.</summary>
    protected abstract string DataModelMsgType { get; }
    /// <summary>Determines whether <paramref name="obj"/> represents a top-level A2UI protocol message.</summary>
    protected abstract bool IsProtocolMsg(JsonObject obj);
    /// <summary>Scans <see cref="JsonBuffer"/> for surface and message metadata before objects complete.</summary>
    protected abstract void SniffMetadata();
    /// <summary>Processes a complete parsed JSON object and returns <c>true</c> if it was handled by the subclass.</summary>
    protected abstract bool HandleCompleteObject(JsonObject obj, string? sid, List<ResponsePart> messages);
    /// <summary>Builds a partial component update message wrapping <paramref name="processedComponents"/>.</summary>
    protected abstract JsonObject ConstructPartialMessage(List<JsonObject> processedComponents, string activeMsgType);
    /// <summary>Gets the protocol message key to use when emitting incremental component updates.</summary>
    protected abstract string? GetActiveMsgTypeForComponents();
    /// <summary>Gets the set of surface IDs whose messages have started yielding.</summary>
    protected abstract HashSet<string> YieldedSurfacesSet { get; }

    /// <summary>Constructs an incremental data model message wrapping <paramref name="deltaPayload"/>.</summary>
    protected virtual JsonObject ConstructSniffedDataModelMessage(string activeMsgType, JsonObject deltaPayload) =>
        new() { [activeMsgType] = deltaPayload };

    /// <summary>Records a detected message type and updates <see cref="ActiveMsgType"/> when applicable.</summary>
    protected void AddMsgType(string msgType)
    {
        if (!MsgTypes.Contains(msgType))
            MsgTypes.Add(msgType);

        if (msgType is "surfaceUpdate" or "updateComponents" or "createSurface")
            ActiveMsgType = msgType;
    }

    /// <summary>
    /// Processes a chunk of text from the LLM stream, returning any yielded parts.
    /// </summary>
    public IReadOnlyList<ResponsePart> ProcessChunk(string chunk)
    {
        var messages = new List<ResponsePart>();
        _buffer += chunk;

        while (true)
        {
            if (!_foundDelimiter)
            {
                var openIdx = _buffer.IndexOf(A2uiConstants.A2uiOpenTag, StringComparison.Ordinal);
                if (openIdx >= 0)
                {
                    var textBefore = _buffer[..openIdx];
                    if (textBefore.Length > 0)
                        messages.Add(new ResponsePart(textBefore));

                    _foundDelimiter = true;
                    _buffer = _buffer[(openIdx + A2uiConstants.A2uiOpenTag.Length)..];
                    // Continue loop to look for close tag
                }
                else
                {
                    // Yield conversational text, but hold back a partial open-tag prefix
                    var keepLen = 0;
                    for (var i = A2uiConstants.A2uiOpenTag.Length - 1; i > 0; i--)
                    {
                        if (_buffer.EndsWith(A2uiConstants.A2uiOpenTag[..i], StringComparison.Ordinal))
                        {
                            keepLen = i;
                            break;
                        }
                    }

                    var safeToYield = _buffer.Length - keepLen;
                    if (safeToYield > 0)
                    {
                        messages.Add(new ResponsePart(_buffer[..safeToYield]));
                        _buffer = _buffer[safeToYield..];
                    }

                    break;
                }
            }

            if (_foundDelimiter)
            {
                var closeIdx = _buffer.IndexOf(A2uiConstants.A2uiCloseTag, StringComparison.Ordinal);
                if (closeIdx >= 0)
                {
                    var jsonFragment = _buffer[..closeIdx];
                    ProcessJsonChunk(jsonFragment, messages);

                    if (!FoundValidJsonInBlock)
                        throw new InvalidOperationException("Failed to parse JSON: No valid JSON object found in A2UI block.");

                    _foundDelimiter = false;
                    ResetJsonState();
                    _buffer = _buffer[(closeIdx + A2uiConstants.A2uiCloseTag.Length)..];
                    // Continue to look for next block
                }
                else
                {
                    // Hold back a partial close-tag prefix
                    var keepLen = 0;
                    for (var i = 1; i < A2uiConstants.A2uiCloseTag.Length; i++)
                    {
                        if (_buffer.EndsWith(A2uiConstants.A2uiCloseTag[..i], StringComparison.Ordinal))
                            keepLen = i;
                    }

                    if (keepLen < _buffer.Length)
                    {
                        var toProcess = _buffer[..(_buffer.Length - keepLen)];
                        _buffer = _buffer[(_buffer.Length - keepLen)..];
                        ProcessJsonChunk(toProcess, messages);
                    }

                    break;
                }
            }
        }

        // Deduplicate: keep only the last (most complete) surfaceUpdate per surface
        foreach (var part in messages)
        {
            if (part.A2uiJson is null) continue;

            var deduped = new List<JsonObject>();
            var seenSu = new HashSet<string>(StringComparer.Ordinal);

            for (var i = part.A2uiJson.Count - 1; i >= 0; i--)
            {
                var m = part.A2uiJson[i] as JsonObject;
                if (m is null) continue;
                if (m["surfaceUpdate"]?["surfaceId"]?.GetValue<string>() is { } sid && !string.IsNullOrEmpty(sid))
                {
                    if (!seenSu.Contains(sid))
                    {
                        deduped.Insert(0, m);
                        seenSu.Add(sid);
                    }
                }
                else
                {
                    deduped.Insert(0, m);
                }
            }

            part.ReplaceA2uiJson(deduped);
        }

        return messages;
    }

    private void ResetJsonState()
    {
        JsonBuffer = "";
        _braceStack.Clear();
        _braceCount = 0;
        InTopLevelList = false;
        _inString = false;
        _stringEscaped = false;
        MsgTypes.Clear();
        FoundValidJsonInBlock = false;
    }

    /// <summary>
    /// Character-by-character JSON chunk processing with brace tracking.
    /// </summary>
    protected void ProcessJsonChunk(string chunk, List<ResponsePart> messages)
    {
        foreach (var ch in chunk)
        {
            var charHandled = false;

            if (!InTopLevelList)
            {
                if (ch == '[')
                {
                    if (_braceCount == 0)
                        InTopLevelList = true;
                    _braceStack.Add(('[', JsonBuffer.Length));
                    JsonBuffer += '[';
                    _braceCount++;
                    charHandled = true;
                }
                else
                {
                    continue; // Skip until we find the opening [
                }
            }

            if (!charHandled && _inString)
            {
                if (_stringEscaped)
                {
                    _stringEscaped = false;
                    if (_braceCount > 0) JsonBuffer += ch;
                }
                else if (ch == '\\')
                {
                    _stringEscaped = true;
                    if (_braceCount > 0) JsonBuffer += ch;
                }
                else if (ch == '"')
                {
                    _inString = false;
                    if (_braceCount > 0) JsonBuffer += ch;
                }
                else
                {
                    if (_braceCount > 0) JsonBuffer += ch;
                }

                charHandled = true;
            }

            if (!charHandled)
            {
                switch (ch)
                {
                    case '"':
                        _inString = true;
                        _stringEscaped = false;
                        if (_braceCount > 0) JsonBuffer += ch;
                        break;

                    case '{':
                        if (_braceCount == 0)
                            MsgTypes.Clear();
                        _braceStack.Add(('{', JsonBuffer.Length));
                        JsonBuffer += '{';
                        _braceCount++;
                        break;

                    case '}':
                        if (_braceStack.Count > 0)
                        {
                            var (bType, startIdx) = _braceStack[^1];
                            _braceStack.RemoveAt(_braceStack.Count - 1);
                            JsonBuffer += '}';
                            _braceCount--;

                            if (_braceCount >= 0)
                            {
                                var objBuffer = JsonBuffer[startIdx..];
                                if (objBuffer.StartsWith('{') && objBuffer.EndsWith('}'))
                                {
                                    try
                                    {
                                        var parsed = JsonNode.Parse(objBuffer);
                                        if (parsed is JsonObject obj)
                                        {
                                            FoundValidJsonInBlock = true;

                                            var isProtocol = InTopLevelList && IsProtocolMsg(obj);
                                            var isComp = obj["id"] is not null && obj["component"] is not null;
                                            var isTopLevel = _braceStack.Count == 0 ||
                                                             (InTopLevelList && _braceStack.Count == 1 && _braceStack[0].Type == '[');

                                            if (isComp)
                                                HandlePartialComponent(obj, messages);
                                            else if (isTopLevel || isProtocol)
                                            {
                                                if (!HandleCompleteObject(obj, SurfaceId, messages))
                                                    YieldMessages([obj], messages);
                                            }

                                            // Compact the buffer by removing processed objects
                                            if (_braceCount == 0 || (InTopLevelList && _braceStack.Count == 1))
                                            {
                                                if (_braceStack.Count == 1 && _braceStack[0].Type == '[')
                                                {
                                                    JsonBuffer = JsonBuffer[..startIdx] + JsonBuffer[(startIdx + objBuffer.Length)..];
                                                }
                                                else
                                                {
                                                    var shift = objBuffer.Length;
                                                    JsonBuffer = JsonBuffer[objBuffer.Length..];
                                                    for (var i = 0; i < _braceStack.Count; i++)
                                                    {
                                                        var (t, idx) = _braceStack[i];
                                                        _braceStack[i] = (t, idx - shift);
                                                    }
                                                }
                                            }
                                        }
                                    }
                                    catch (JsonException)
                                    {
                                        // Parsing failed, continue
                                    }
                                }
                            }
                        }

                        break;

                    case '[':
                        _braceStack.Add(('[', JsonBuffer.Length));
                        JsonBuffer += '[';
                        _braceCount++;
                        break;

                    case ']':
                        if (_braceStack.Count > 0 && _braceStack[^1].Type == '[')
                        {
                            _braceStack.RemoveAt(_braceStack.Count - 1);
                            JsonBuffer += ']';
                            _braceCount--;
                            if (_braceCount == 0)
                                InTopLevelList = false;
                        }

                        break;

                    default:
                        if (_braceCount > 0) JsonBuffer += ch;
                        break;
                }
            }

            // Sniff metadata on key delimiters
            if (_braceCount > 0 && (ch == '"' || ch == ':' || ch == ',' || ch == '}' || ch == ']'))
                SniffMetadata();
        }

        // Sniff for partial components and data model at end of chunk
        if (_braceCount >= 1 && JsonBuffer.Length > 0)
        {
            SniffPartialComponent(messages);
            SniffPartialDataModel(messages);
        }

        if (TopologyDirty)
        {
            YieldReachable(messages, checkRoot: false, raiseOnOrphans: false);
            TopologyDirty = false;
        }
    }

    /// <summary>
    /// Attempts to fix a partial JSON fragment by closing open strings and brackets.
    /// </summary>
    protected string FixJson(string fragment)
    {
        var fixed_ = fragment.TrimEnd();
        if (string.IsNullOrEmpty(fixed_)) return "";

        var stack = new List<char>();
        var inString = false;
        var escaped = false;
        var lastQuoteIdx = -1;

        for (var i = 0; i < fixed_.Length; i++)
        {
            var ch = fixed_[i];
            if (escaped) { escaped = false; continue; }
            if (ch == '\\') { escaped = true; continue; }
            if (ch == '"')
            {
                inString = !inString;
                if (inString) lastQuoteIdx = i;
            }
            else if (!inString)
            {
                if (ch is '{' or '[') stack.Add(ch);
                else if (ch is '}' or ']' && stack.Count > 0) stack.RemoveAt(stack.Count - 1);
            }
        }

        // Auto-close open strings for cuttable keys only
        if (inString && lastQuoteIdx >= 0)
        {
            if (escaped)
            {
                // Trailing backslash at the end of a chunk cannot be closed until the next character arrives.
                return "";
            }

            // Also check for an incomplete \uXXXX escape at the tail of the string
            var strContent = fixed_[(lastQuoteIdx + 1)..];
            if (Regex.IsMatch(strContent, @"(?<!\\)\\u[0-9a-fA-F]{0,3}$"))
            {
                return "";
            }

            var prefix = fixed_[..lastQuoteIdx].TrimEnd();
            if (prefix.EndsWith(":", StringComparison.Ordinal))
            {
                var keyMatch = Regex.Match(prefix, @"""([^""]+)""\s*:\s*$");
                if (keyMatch.Success)
                {
                    var key = keyMatch.Groups[1].Value;
                    if (!CuttableKeySet.Contains(key)) return "";

                    // Don't cut URL-like values
                    var strVal = fixed_[(lastQuoteIdx + 1)..];
                    if (strVal.StartsWith("http://", StringComparison.Ordinal) ||
                        strVal.StartsWith("https://", StringComparison.Ordinal) ||
                        strVal.StartsWith("data:", StringComparison.Ordinal) ||
                        (key == "valueString" && strVal.StartsWith("/", StringComparison.Ordinal)))
                        return "";

                    if (key == "valueString")
                    {
                        // Check if key-name in data model suggests URL
                        var prevKeyMatches = Regex.Matches(prefix[^Math.Min(200, prefix.Length)..], @"""key""\s*:\s*""([^""]+)""");
                        if (prevKeyMatches.Count > 0)
                        {
                            var dataKey = prevKeyMatches[^1].Groups[1].Value.ToLowerInvariant();
                            if (dataKey.Contains("url") || dataKey.Contains("link") ||
                                dataKey.Contains("src") || dataKey.Contains("href") ||
                                dataKey.Contains("image"))
                                return "";
                        }
                    }
                }
            }

            fixed_ += '"';
        }

        // Remove trailing comma
        fixed_ = fixed_.TrimEnd();
        if (fixed_.EndsWith(',')) fixed_ = fixed_[..^1].TrimEnd();

        // Check for incomplete number literal at end of fragment (e.g. "-", "42.", "1e", "1e-")
        if (!inString && Regex.IsMatch(fixed_, @"[:\[,]\s*(?:-|\d+\.|\d+(?:\.\d+)?[eE][+-]?)$"))
        {
            return "";
        }

        // Close open brackets/braces
        for (var i = stack.Count - 1; i >= 0; i--)
            fixed_ += stack[i] == '{' ? '}' : ']';

        return Regex.Replace(
            fixed_,
            @"(?<!\\)\\u([dD][89a-bA-B][0-9a-fA-F]{2})(?!\\u[dD][c-fC-F][0-9a-fA-F]{2})",
            "__A2UI_LONE_SURROGATE_$1__");
    }

    private static void RestoreLoneSurrogates(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var kv in obj.ToList())
                {
                    if (kv.Value is JsonValue val && val.TryGetValue<string>(out var s) &&
                        s.Contains("__A2UI_LONE_SURROGATE_", StringComparison.Ordinal))
                    {
                        var restored = Regex.Replace(
                            s,
                            @"__A2UI_LONE_SURROGATE_([0-9a-fA-F]{4})__",
                            m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
                        obj[kv.Key] = JsonValue.Create(restored);
                    }
                    else
                    {
                        RestoreLoneSurrogates(kv.Value);
                    }
                }

                break;
            case JsonArray arr:
                for (var i = 0; i < arr.Count; i++)
                {
                    if (arr[i] is JsonValue val && val.TryGetValue<string>(out var s) &&
                        s.Contains("__A2UI_LONE_SURROGATE_", StringComparison.Ordinal))
                    {
                        var restored = Regex.Replace(
                            s,
                            @"__A2UI_LONE_SURROGATE_([0-9a-fA-F]{4})__",
                            m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
                        arr[i] = JsonValue.Create(restored);
                    }
                    else
                    {
                        RestoreLoneSurrogates(arr[i]);
                    }
                }

                break;
        }
    }

    /// <summary>Deduplicates, validates, and appends messages to <paramref name="output"/>.</summary>
    protected void YieldMessages(
        List<JsonObject> messagesToYield,
        List<ResponsePart> output,
        bool strictIntegrity = true)
    {
        var config = strictIntegrity ? ValidationConfig.Strict : ValidationConfig.Relaxed;
        
        foreach (var m in messagesToYield)
        {
            if (!DeduplicateDataModel(m, strictIntegrity)) continue;

            if (Validator is not null)
            {
                try
                {
                    Validator.Validate(m, rootId: RootId, config);
                }
                catch (InvalidOperationException ex)
                {
                    if (strictIntegrity)
                        throw new InvalidOperationException($"Validation failed: {ex.Message}", ex);
                    continue;
                }
            }

            AppendToMessages(m, output);
        }
    }

    private static void AppendToMessages(JsonObject m, List<ResponsePart> output)
    {
        var mClone = (JsonObject)m.DeepClone();
        if (output.Count > 0 && output[^1].A2uiJson is not null)
            // Append to existing a2ui list in the last part
            output[^1].AppendA2ui(mClone);
        else if (output.Count > 0 && output[^1].A2uiJson is null)
            // Set a2ui on the last text-only part (mirrors Python behavior)
            output[^1].InitA2ui(mClone);
        else
            output.Add(new ResponsePart(text: "", a2UiJson: [mClone]));
    }

    /// <summary>Filters duplicate incremental data model payloads, returning <c>true</c> if <paramref name="m"/> should be emitted.</summary>
    protected virtual bool DeduplicateDataModel(JsonObject m, bool strictIntegrity) => true;

    /// <summary>Clears tracked state for surface <paramref name="sid"/> and marks it as deleted.</summary>
    protected void DeleteSurface(string sid)
    {
        PendingMessages.Remove(sid);
        YieldedIds.Remove(sid);
        _yieldedContents.Keys.Where(k => k.Surface == sid).ToList()
            .ForEach(k => _yieldedContents.Remove(k));
        YieldedSurfacesSet.Remove(sid);
        YieldedStartMessages.Remove(sid);
        _deletedSurfaces.Add(sid);
    }

    /// <summary>Determines whether surface <paramref name="sid"/> has been deleted in the stream.</summary>
    protected bool IsDeleted(string sid) => _deletedSurfaces.Contains(sid);

    private void HandlePartialComponent(JsonObject comp, List<ResponsePart> messages)
    {
        var compId = comp["id"]?.GetValue<string>();
        if (compId is null) return;

        // Skip components with empty dictionaries in their properties (not yet fully streamed)
        var compDef = comp["component"];
        if (compDef is JsonValue sv && sv.TryGetValue<string>(out _))
        {
            if (HasEmptyDict(comp)) return;
        }
        else if (HasEmptyDict(compDef))
            return;

        // Check required fields
        if (compDef is JsonObject structuredComp)
        {
            var compType = structuredComp.FirstOrDefault().Key;
            if (compType is not null && RequiredFieldsMap.TryGetValue(compType, out var required))
            {
                var props = structuredComp[compType] as JsonObject;
                if (props is not null)
                {
                    foreach (var req in required)
                        if (!props.ContainsKey(req)) return;
                }
            }
        }
        else if (compDef is JsonValue sv2 && sv2.TryGetValue<string>(out var compType2))
        {
            if (RequiredFieldsMap.TryGetValue(compType2, out var required))
            {
                foreach (var req in required)
                    if (!comp.ContainsKey(req)) return;
            }
        }

        SeenComponents[compId] = comp;
        TopologyDirty = true;
    }

    private static bool HasEmptyDict(JsonNode? node)
    {
        return node switch
        {
            JsonObject obj => !obj.Any() || obj.Select(kv => kv.Value).Any(v => HasEmptyDict(v)),
            JsonArray arr => arr.Any(item => HasEmptyDict(item)),
            _ => false,
        };
    }

    private void SniffPartialComponent(List<ResponsePart> messages)
    {
        if (!JsonBuffer.Contains($"\"{A2uiConstants.CatalogComponentsKey}\"", StringComparison.Ordinal))
            return;

        for (var i = _braceStack.Count - 1; i >= 0; i--)
        {
            var (bType, startIdx) = _braceStack[i];
            if (bType != '{') continue;
            var rawFragment = JsonBuffer[startIdx..];
            if (string.IsNullOrEmpty(rawFragment)) continue;

            var fixedFragment = FixJson(rawFragment);
            try
            {
                var parsed = JsonNode.Parse(fixedFragment);
                RestoreLoneSurrogates(parsed);
                if (parsed is JsonObject obj &&
                    obj["id"]?.GetValue<string>() is { } _ &&
                    obj["component"] is not null)
                {
                    var compVal = obj["component"];
                    if ((compVal is JsonValue sv && sv.TryGetValue<string>(out _)) ||
                        (compVal is JsonObject cobj && cobj.Count > 0))
                    {
                        HandlePartialComponent(obj, messages);
                    }
                }
            }
            catch
            {
                // Ignore parse errors
            }
        }
    }

    /// <summary>Inspects partial JSON buffers for streamable data model deltas.</summary>
    protected virtual void SniffPartialDataModel(List<ResponsePart> messages) { }

    /// <summary>
    /// Yields a partial message with all currently reachable components.
    /// </summary>
    protected void YieldReachable(
        List<ResponsePart> messages,
        bool checkRoot = false,
        bool raiseOnOrphans = false)
    {
        var activeMsgType = GetActiveMsgTypeForComponents();
        if (RootId is null || activeMsgType is null) return;
        if (SurfaceId is null) return;

        var sid = SurfaceId;
        if (!YieldedSurfacesSet.Contains(sid) && BufferedStartMessage is null) return;

        try
        {
            var componentsToAnalyze = SeenComponents.Values.ToList();

            if (checkRoot && !SeenComponents.ContainsKey(RootId))
                throw new InvalidOperationException(
                    $"No root component (id='{RootId}') found in {activeMsgType}");

            var reachableIds = ComponentTopologyHelpers.AnalyzeTopology(
                RootId, componentsToAnalyze, RefFieldsMap, raiseOnOrphans);

            var availableReachable = reachableIds.Intersect(SeenComponents.Keys).ToHashSet(StringComparer.Ordinal);

            if (checkRoot && availableReachable.Count == 0)
                throw new InvalidOperationException(
                    $"No root component (id='{RootId}') found in {activeMsgType}");

            // Build processed component list with placeholder injection
            var processedComponents = new List<JsonObject>();
            var extraComponents = new List<JsonObject>();
            var yieldedForSurface = YieldedIds.TryGetValue(sid, out var ys) ? ys : new HashSet<string>();

            foreach (var rid in availableReachable.Order(StringComparer.Ordinal))
            {
                var comp = (JsonObject)SeenComponents[rid].DeepClone();
                var reYielding = yieldedForSurface.Contains(rid);
                ProcessComponentTopology(comp, extraComponents, inlineResolved: reYielding);
                processedComponents.Add(comp);
            }

            if (extraComponents.Count > 0 && !CanUsePlaceholder)
            {
                // Cannot synthesize placeholder components when the catalog doesn't define the placeholder component type.
                return;
            }

            processedComponents.AddRange(extraComponents);

            if (IsDeleted(sid)) return;

            // Check if we have new or updated components
            var shouldYield = availableReachable.Except(yieldedForSurface).Any();
            if (!shouldYield)
            {
                foreach (var comp in processedComponents)
                {
                    var cid = comp["id"]?.GetValue<string>() ?? "";
                    var contentStr = comp.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
                    if (_yieldedContents.GetValueOrDefault((sid, cid)) != contentStr)
                    {
                        shouldYield = true;
                        break;
                    }
                }
            }

            if (shouldYield)
            {
                if (BufferedStartMessage is not null && !YieldedStartMessages.Contains(sid))
                {
                    YieldMessages([BufferedStartMessage], messages, strictIntegrity: true);
                    YieldedStartMessages.Add(sid);
                    YieldedSurfacesSet.Add(sid);
                }

                var partialMsg = ConstructPartialMessage(processedComponents, activeMsgType);
                YieldMessages([partialMsg], messages, strictIntegrity: false);

                if (!YieldedIds.ContainsKey(sid))
                    YieldedIds[sid] = new HashSet<string>(StringComparer.Ordinal);
                YieldedIds[sid].UnionWith(availableReachable);

                foreach (var comp in processedComponents)
                {
                    var cid = comp["id"]?.GetValue<string>() ?? "";
                    RecordYieldedContent(sid, cid, comp);
                }
            }
        }
        catch (InvalidOperationException ex)
        {
            var msg = ex.Message;
            if (msg.Contains("Circular reference") || msg.Contains("Self-reference"))
                throw;

            if (raiseOnOrphans || msg.Contains("recursion", StringComparison.OrdinalIgnoreCase) || checkRoot)
                throw;
        }
    }

    /// <summary>Records the serialized JSON of a yielded component to suppress redundant re-emissions.</summary>
    protected void RecordYieldedContent(string sid, string cid, JsonObject comp)
    {
        _yieldedContents[(sid, cid)] = comp.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
    }

    private string GetPlaceholderId(string childId) => $"loading_{childId}";

    private void ProcessComponentTopology(
        JsonObject comp,
        List<JsonObject> extraComponents,
        bool inlineResolved = false)
    {
        var compDef = comp["component"];

        if (compDef is JsonObject)
            TraverseNode(compDef, comp, extraComponents, comp["id"]?.GetValue<string>() ?? "unknown");
        else
            TraverseNode(comp, comp, extraComponents, comp["id"]?.GetValue<string>() ?? "unknown");
    }

    private void TraverseNode(
        JsonNode? node,
        JsonObject rootComp,
        List<JsonObject> extraComponents,
        string compId)
    {
        if (node is JsonObject obj)
        {
            // Handle path placeholders and v0.8 path heuristic (add leading slash)
            if (obj["path"] is JsonValue pathVal && pathVal.TryGetValue<string>(out var pathStr) && pathStr is not null)
            {
                if (pathStr.StartsWith('/'))
                {
                    var key = pathStr.TrimStart('/');
                    if (!obj.ContainsKey("componentId"))
                    {
                        obj.Clear();
                        obj["path"] = "/" + key;
                    }
                }
                else if (CatalogVersion is not A2uiVersion.V09 and not A2uiVersion.V091)
                {
                    // v0.8 only: add leading slash to paths missing one
                    obj["path"] = "/" + pathStr;
                }
            }

            // Handle child reference pruning
            foreach (var refField in new[] { "children", "explicitList", "child", "contentChild", "entryPointChild", "componentId" })
            {
                if (!obj.ContainsKey(refField)) continue;

                var fieldVal = obj[refField];
                if (fieldVal is JsonArray arr)
                {
                    var validChildren = new JsonArray();
                    foreach (var item in arr)
                    {
                        if (item is JsonValue idVal && idVal.TryGetValue<string>(out var childId))
                        {
                            if (SeenComponents.ContainsKey(childId))
                                validChildren.Add((JsonNode)childId);
                            else
                            {
                                var placeholderId = GetPlaceholderId(childId);
                                validChildren.Add((JsonNode)placeholderId);
                                AddPlaceholder(placeholderId, extraComponents);
                            }
                        }
                    }

                    // If list is empty, check if there's an open list in the buffer
                    if (validChildren.Count == 0 && (refField is "children" or "explicitList"))
                    {
                        var term = $"\"{refField}\"";
                        if (JsonBuffer.Contains(term, StringComparison.Ordinal))
                        {
                            var afterField = JsonBuffer.Split(term)[^1];
                            var bracketIdx = afterField.IndexOf('[');
                            if (bracketIdx >= 0 && !afterField[bracketIdx..].Contains(']'))
                            {
                                var placeholderId = $"loading_children_{compId}";
                                validChildren.Add((JsonNode)placeholderId);
                                AddPlaceholder(placeholderId, extraComponents);
                            }
                        }
                    }

                    obj[refField] = validChildren;
                }
                else if (fieldVal is JsonValue sv && sv.TryGetValue<string>(out var singleChildId))
                {
                    if (!SeenComponents.ContainsKey(singleChildId))
                    {
                        var placeholderId = GetPlaceholderId(singleChildId);
                        obj[refField] = placeholderId;
                        AddPlaceholder(placeholderId, extraComponents);
                    }
                }
            }

            // Recurse into all values
            foreach (var kv in obj.ToList())
                TraverseNode(kv.Value, rootComp, extraComponents, compId);
        }
        else if (node is JsonArray arr)
        {
            foreach (var item in arr)
                TraverseNode(item, rootComp, extraComponents, compId);
        }
    }

    private void AddPlaceholder(string placeholderId, List<JsonObject> extraComponents)
    {
        if (!extraComponents.Any(ec => ec["id"]?.GetValue<string>() == placeholderId))
        {
            var placeholder = new JsonObject { ["id"] = placeholderId };
            foreach (var kv in PlaceholderComponent)
                placeholder[kv.Key] = kv.Value?.DeepClone();
            extraComponents.Add(placeholder);
        }
    }

    /// <summary>Filters out incomplete streaming data model entries that do not yet carry both a key and a value.</summary>
    protected List<JsonObject> PruneIncompleteDataModelEntries(List<JsonObject> entries)
    {
        var pruned = new List<JsonObject>();
        foreach (var entry in entries)
        {
            var hasVal = false;
            foreach (var vkey in new[] { "value", "valueString", "valueNumber", "valueBoolean" })
            {
                if (entry.ContainsKey(vkey)) { hasVal = true; break; }
            }

            if (entry["valueMap"] is JsonArray vmArr)
            {
                var rawList = vmArr.OfType<JsonObject>().ToList();
                var prunedMap = PruneIncompleteDataModelEntries(rawList);
                if (!prunedMap.Any() && rawList.Count > 0)
                    entry.Remove("valueMap");
                else
                {
                    var newArr = new JsonArray();
                    foreach (var pm in prunedMap) newArr.Add(pm.DeepClone());
                    entry["valueMap"] = newArr;
                    hasVal = true;
                }
            }

            if (hasVal && entry.ContainsKey("key"))
                pruned.Add(entry);
        }

        return pruned;
    }

    /// <summary>Converts v0.8 <c>contents</c> arrays or v0.9 object maps into a flat dictionary.</summary>
    protected Dictionary<string, object?> ParseContentsToDict(JsonNode? rawContents)
    {
        var res = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (rawContents is JsonObject dictStyle)
        {
            foreach (var kv in dictStyle)
                res[kv.Key] = kv.Value;
            return res;
        }

        if (rawContents is not JsonArray arr) return res;

        foreach (var item in arr.OfType<JsonObject>())
        {
            var key = item["key"]?.GetValue<string>();
            if (key is null) continue;

            object? val = null;
            foreach (var vkey in new[] { "value", "valueString", "valueNumber", "valueBoolean" })
            {
                if (item[vkey] is not null) { val = item[vkey]; break; }
            }

            if (val is null && item["valueMap"] is not null)
                val = ParseContentsToDict(item["valueMap"]);

            if (key is not null && val is not null)
                res[key] = val;
        }

        return res;
    }

    /// <summary>Updates internal data model tracking state from a parsed data model message.</summary>
    protected virtual void UpdateDataModel(JsonObject update, List<ResponsePart> messages)
    {
        // Subclasses may override to track data model state
    }
}
