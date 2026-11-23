using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Exceptions;
using A2UI.AgentSdk.InferenceFormats.Shared;
using A2UI.AgentSdk.Parser;
using A2UI.AgentSdk.Prompt;
using A2UI.AgentSdk.Schema;
using A2UI.AgentSdk.Utils;

namespace A2UI.AgentSdk.InferenceFormats.DirectJson;

public static partial class DirectJsonBlocks
{
    public const string OpenTag = "<a2ui-json>";
    public const string CloseTag = "</a2ui-json>";

    public static readonly Regex OpenTagRegex = new(@"<a2ui-json(?:\s[^>]*)?>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    public static readonly Regex CloseTagRegex = new(@"</a2ui-json\s*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    public static readonly Regex OpenTagStartRegex = new(@"<a2ui-json\s[^>]*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CloseTagStartRegex = new(@"</a2ui-json\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string? CleanJsonPayload(string text, int? end = null)
    {
        var slice = end.HasValue ? text[..end.Value] : text;
        var cleaned = ResponseBlockTokenizer.CleanRawPayload(slice);
        return cleaned.Length > 0 ? cleaned : null;
    }

    public static int PossibleTagStart(string text)
    {
        var idx = text.IndexOf('<');
        while (idx >= 0)
        {
            if (IsTagPrefix(text, idx, OpenTag) || OpenTagStartRegex.IsMatch(text[idx..]))
                return idx;
            idx = text.IndexOf('<', idx + 1);
        }
        return text.Length;
    }

    internal static bool IsTagPrefix(string text, int idx, string tag)
    {
        var rem = text.Length - idx;
        return rem < tag.Length && tag.StartsWith(text[idx..], StringComparison.OrdinalIgnoreCase);
    }

    internal static int? PayloadStart(string block, int end)
    {
        var start = 0;
        while (start < end && char.IsWhiteSpace(block[start]))
            start++;
        var prefixLen = end - start;
        if (prefixLen <= 3 && "```".StartsWith(block[start..end], StringComparison.Ordinal))
            return null;
        if (end - start >= 3 && string.Compare(block, start, "```", 0, 3, StringComparison.Ordinal) == 0)
        {
            var nl = block.IndexOf('\n', start, end - start);
            return nl < 0 ? null : nl + 1;
        }
        if (start < end && block[start] == '`')
        {
            while (start < end && (block[start] == '`' || char.IsWhiteSpace(block[start])))
                start++;
        }
        return start;
    }

    internal static int TrailingFenceStart(string block, int start, int end)
    {
        var fence = end;
        while (fence > start && char.IsWhiteSpace(block[fence - 1]))
            fence--;
        while (fence > start && (block[fence - 1] == '-' || char.ToLowerInvariant(block[fence - 1]) is >= 'a' and <= 'z'))
            fence--;
        var ticks = 0;
        while (ticks < 3 && fence > start && block[fence - 1] == '`')
        {
            fence--;
            ticks++;
        }
        if (ticks == 0)
            return end;
        while (fence > start && char.IsWhiteSpace(block[fence - 1]))
            fence--;
        return fence;
    }

    internal sealed class BlockScanner
    {
        private readonly int _start;
        private int _i;
        private bool _inString;

        public BlockScanner(int start)
        {
            _start = start;
            _i = start;
        }

        public (int? CloseStart, int ReadableEnd) Scan(string content)
        {
            var i = _i;
            var n = content.Length;
            var inString = _inString;
            try
            {
                while (i < n)
                {
                    if (inString)
                    {
                        var quote = content.IndexOf('"', i);
                        var escapeLimit = quote >= 0 ? quote - i : n - i;
                        var escape = content.IndexOf('\\', i, escapeLimit);
                        if (escape >= 0)
                        {
                            i = escape + 2;
                            continue;
                        }
                        if (quote < 0)
                        {
                            i = n;
                            break;
                        }
                        inString = false;
                        i = quote + 1;
                        continue;
                    }

                    var c = content[i];
                    if (c == '"')
                    {
                        inString = true;
                    }
                    else if (c == '<')
                    {
                        var tail = content[i..];
                        var m = CloseTagRegex.Match(tail);
                        if (m.Success && m.Index == 0)
                            return (i, i - _start);
                        if (IsTagPrefix(content, i, CloseTag) || CloseTagStartRegex.IsMatch(tail))
                            return (null, i - _start);
                    }
                    i++;
                }

                return (null, n - _start);
            }
            finally
            {
                _i = i;
                _inString = inString;
            }
        }
    }

    public static List<JsonObject> ParseBlockMessages(string jsonText)
    {
        var cleaned = CleanJsonPayload(jsonText);
        if (string.IsNullOrEmpty(cleaned))
        {
            throw new A2uiCompilationParseError("The direct JSON block is empty.", rawContent: jsonText);
        }

        JsonNode? parsed;
        try
        {
            parsed = DirectJsonJsonReader.ReadJson(cleaned);
        }
        catch (FormatException ex)
        {
            throw new A2uiCompilationParseError($"The direct JSON block is not JSON: {ex.Message}", rawContent: cleaned, innerException: ex);
        }

        if (parsed is JsonObject singleObj)
        {
            return [singleObj];
        }

        if (parsed is JsonArray arr)
        {
            if (arr.Count == 0)
            {
                throw new A2uiCompilationValidationError("A2UI JSON list is empty.", rawContent: cleaned);
            }

            var list = new List<JsonObject>(arr.Count);
            foreach (var item in arr)
            {
                if (item is not JsonObject itemObj)
                {
                    throw new A2uiCompilationValidationError(
                        $"Expected a list of JSON objects or a single JSON object, but got list containing {item?.GetType().Name ?? "null"}",
                        rawContent: cleaned);
                }

                list.Add((JsonObject)itemObj.DeepClone());
            }

            return list;
        }

        throw new A2uiCompilationValidationError(
            $"Expected a list of JSON objects or a single JSON object, but got {parsed?.GetType().Name ?? "null"}",
            rawContent: cleaned);
    }
}

public sealed class DirectJsonDecompiler
{
    private static readonly JsonSerializerOptions IndentedOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly IReadOnlyList<A2uiCatalog>? _catalogs;

    public DirectJsonDecompiler(IEnumerable<A2uiCatalog>? catalogs = null)
    {
        if (catalogs is not null)
        {
            _catalogs = CatalogHelpers.CheckCatalogs(catalogs);
        }
    }

    public string Decompile(IEnumerable<JsonObject> messages, bool includeTags = false)
    {
        var dicts = MessageHelpers.ToMessageDicts(messages);
        if (dicts.Count == 0)
        {
            return "[]";
        }

        _ = MessageHelpers.ToMessageModels(dicts);
        if (_catalogs is not null)
        {
            CheckProtocolVersions(dicts, CatalogHelpers.CatalogsProtocolVersion(_catalogs));
            RendererState.ValidatePayload(dicts, _catalogs);
        }

        var arr = new JsonArray();
        foreach (var d in dicts)
        {
            arr.Add(d.DeepClone());
        }

        var jsonText = arr.ToJsonString(IndentedOptions).Replace("\r\n", "\n");
        return includeTags
            ? $"{DirectJsonBlocks.OpenTag}\n{jsonText}\n{DirectJsonBlocks.CloseTag}"
            : jsonText;
    }

    public string WrapDecompiledBlocks(IEnumerable<string> blocks) =>
        string.Join("\n\n", blocks.Select(b => $"{DirectJsonBlocks.OpenTag}\n{b}\n{DirectJsonBlocks.CloseTag}"));

    private static void CheckProtocolVersions(IReadOnlyList<JsonObject> dicts, string expectedVersion)
    {
        var expectedVer = A2uiVersionExtensions.ToProtocolVersion(expectedVersion);
        for (var idx = 0; idx < dicts.Count; idx++)
        {
            var msg = dicts[idx];
            var msgVersion = msg["version"]?.GetValue<string>() ?? "v0.8";
            if (!A2uiVersionExtensions.TryToProtocolVersion(msgVersion, out var actualVer) || !IsProtocolVersionCompatible(actualVer, expectedVer))
            {
                throw new A2uiValidationError(
                    $"Message at index {idx} has protocol version '{msgVersion}', which does not match catalog protocol version '{expectedVersion}'.");
            }
        }
    }

    private static bool IsProtocolVersionCompatible(A2uiVersion actual, A2uiVersion expected) =>
        actual == expected || (expected == A2uiVersion.V091 && actual == A2uiVersion.V09);
}

public static class DirectJsonSchemaPrompt
{
    public const string A2uiSchemaBlockStart = "---BEGIN A2UI JSON SCHEMA---";
    public const string A2uiSchemaBlockEnd = "---END A2UI JSON SCHEMA---";
    public const string CatalogSchemaHeader = "### Catalog Schema:";

    private static readonly JsonSerializerOptions CompactRelaxedOptions = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string ProtocolSchemaPrompt(
        IReadOnlyList<A2uiCatalog> catalogs,
        IReadOnlyList<string>? allowedMessages = null)
    {
        var checkedCatalogs = CatalogHelpers.CheckCatalogs(catalogs);
        var version = CatalogHelpers.CatalogsProtocolVersion(checkedCatalogs);
        var ver = A2uiVersionExtensions.ToProtocolVersion(version);
        var a2rSchema = SchemaPruning.LoadAgentToRendererSchema(version);
        if (allowedMessages is not null)
        {
            a2rSchema = SchemaPruning.PruneMessagesSchema(a2rSchema, ver.CanonicalValue(), allowedMessages);
        }

        var catalogDocs = checkedCatalogs.Select(c => c.ToJson()).ToArray();
        var referencing = new List<JsonObject>(catalogDocs) { a2rSchema };
        var rawCommon = SchemaPruning.LoadCommonTypesSchema(version);
        var commonTypes = SchemaPruning.PruneCommonTypesSchema(rawCommon, referencing.ToArray());

        var heading = ver == A2uiVersion.V10
            ? "### Agent to Renderer Schema:"
            : "### Server To Client Schema:";
        var parts = new List<string>
        {
            $"{A2uiSchemaBlockStart}\n\n{heading}\n{SerializeCompactJson(a2rSchema)}",
        };

        if (commonTypes["$defs"] is JsonObject defs && defs.Count > 0)
        {
            parts.Add($"### Common Types Schema:\n{SerializeCompactJson(commonTypes)}");
        }

        parts.Add(A2uiSchemaBlockEnd);
        return string.Join("\n\n", parts);
    }

    public static string CatalogSchemaPrompt(IReadOnlyList<A2uiCatalog> catalogs)
    {
        var checkedCatalogs = CatalogHelpers.CheckCatalogs(catalogs);
        var blocks = new List<string>();
        foreach (var cat in checkedCatalogs)
        {
            var catDoc = cat.ToJson();
            blocks.Add(
                $"{A2uiSchemaBlockStart}\n\n{CatalogSchemaHeader}\n{SerializeCompactJson(catDoc)}\n\n{A2uiSchemaBlockEnd}");
        }

        return string.Join("\n\n", blocks);
    }

    public static string RenderSchemaDefinitions(
        IReadOnlyList<A2uiCatalog> catalogs,
        AgentCallableFunctions? agentConnectedFunctions = null,
        IReadOnlyList<string>? allowedMessages = null)
    {
        var protocolBlock = ProtocolSchemaPrompt(catalogs, allowedMessages);
        var catalogBlock = CatalogSchemaPrompt(catalogs);
        return $"{protocolBlock}\n\n{catalogBlock}";
    }

    /// <summary>
    /// Formats a JsonNode using compact JSON without spaces (<c>separators=(",", ":")</c>).
    /// </summary>
    public static string SerializeCompactJson(JsonNode? node) =>
        node is null ? "null" : node.ToJsonString(CompactRelaxedOptions);

    /// <summary>
    /// Formats a JsonNode matching Python's default <c>json.dumps(obj)</c> spacing (<c>": "</c> and <c>", "</c>).
    /// </summary>
    public static string SerializePythonStyleJson(JsonNode? node)
    {
        if (node is null)
        {
            return "null";
        }

        if (node is JsonObject obj)
        {
            if (obj.Count == 0)
            {
                return "{}";
            }

            var props = new List<string>(obj.Count);
            foreach (var (k, v) in obj)
            {
                var keyJson = JsonValue.Create(k)!.ToJsonString(CompactRelaxedOptions);
                props.Add($"{keyJson}: {SerializePythonStyleJson(v)}");
            }

            return "{" + string.Join(", ", props) + "}";
        }

        if (node is JsonArray arr)
        {
            if (arr.Count == 0)
            {
                return "[]";
            }

            var items = new List<string>(arr.Count);
            foreach (var item in arr)
            {
                items.Add(SerializePythonStyleJson(item));
            }

            return "[" + string.Join(", ", items) + "]";
        }

        return node.ToJsonString(CompactRelaxedOptions);
    }
}

public sealed class DirectJsonPromptGenerator : PromptGenerator
{
    public const string InlineCatalogName = "inline_catalog";

    private readonly IReadOnlyList<A2uiCatalog> _catalogs;
    private readonly IReadOnlyList<IReadOnlyList<JsonObject>>? _examples;
    private readonly IReadOnlyList<string>? _allowedMessages;
    private readonly DirectJsonDecompiler _decompiler;

    public DirectJsonPromptGenerator(
        IEnumerable<A2uiCatalog> catalogs,
        IEnumerable<IEnumerable<JsonObject>>? examples = null,
        IEnumerable<string>? allowedMessages = null,
        AgentCallableFunctions? agentConnectedFunctions = null,
        DirectJsonDecompiler? decompiler = null)
    {
        _catalogs = CatalogHelpers.CheckCatalogs(catalogs);
        agentConnectedFunctions?.ValidateAgainstCatalogs(_catalogs);
        _examples = examples?.Select(t => (IReadOnlyList<JsonObject>)t.Select(m => (JsonObject)m.DeepClone()).ToList()).ToList();
        _allowedMessages = allowedMessages?.ToList();
        _decompiler = decompiler ?? new DirectJsonDecompiler();
    }

    public override IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;
    public IReadOnlyList<IReadOnlyList<JsonObject>>? Examples => _examples;
    public IReadOnlyList<string>? AllowedMessages => _allowedMessages;

    public override string GenerateBaseRules(IReadOnlyList<string>? allowedMessages = null)
    {
        var effectiveAllowed = allowedMessages ?? _allowedMessages;
        var protocolBlock = DirectJsonSchemaPrompt.ProtocolSchemaPrompt(_catalogs, effectiveAllowed);
        return $"{A2uiConstants.DefaultWorkflowRules}\n\n{protocolBlock}";
    }

    public override string GenerateCatalogInstructions(
        bool includeSchema = true,
        A2uiCatalog? catalog = null)
    {
        if (!includeSchema)
        {
            return "";
        }

        var targetCatalogs = catalog is not null ? new[] { catalog } : _catalogs;
        return DirectJsonSchemaPrompt.CatalogSchemaPrompt(targetCatalogs);
    }

    public override string GenerateExamples(
        A2uiCatalog? catalog = null,
        bool validate = false)
    {
        if (_examples is null || _examples.Count == 0)
        {
            return "";
        }

        var activeCatalogs = _catalogs.ToList();
        if (catalog is not null)
        {
            activeCatalogs = [catalog, .. activeCatalogs.Where(c => !ReferenceEquals(c, catalog))];
        }

        var blocks = new List<string>();
        foreach (var turn in _examples)
        {
            var dicts = MessageHelpers.ToMessageDicts(turn);
            if (validate)
            {
                RendererState.ValidatePayload(dicts, activeCatalogs);
            }

            var decompiled = _decompiler.Decompile(dicts);
            blocks.Add($"{DirectJsonBlocks.OpenTag}\n{decompiled}\n{DirectJsonBlocks.CloseTag}");
        }

        return string.Join("\n\n", blocks);
    }

    public override string GenerateSystemPrompt(
        string? roleDescription = null,
        string? workflowDescription = null,
        string? uiDescription = null,
        IEnumerable<string>? examplePaths = null,
        bool includeSchema = true,
        bool validateExamples = true)
    {
        if (examplePaths is not null)
        {
            var promptParts = AssembleInstructions(roleDescription, workflowDescription, uiDescription);
            var baseAndCatalog = AssembleInstructions(
                this,
                includeSchema: includeSchema,
                includeExamples: false);
            if (!string.IsNullOrEmpty(baseAndCatalog))
            {
                promptParts.Add(baseAndCatalog);
            }

            var examplesStr = ExamplesLoader.LoadExamples(
                examplePaths,
                _catalogs,
                msgs => _decompiler.Decompile(msgs, includeTags: true),
                validate: validateExamples);
            if (!string.IsNullOrEmpty(examplesStr))
            {
                promptParts.Add($"### Examples:\n\n{examplesStr}");
            }

            return string.Join("\n\n", promptParts);
        }

        return Generate(
            roleDescription: roleDescription,
            workflowDescription: workflowDescription,
            uiDescription: uiDescription,
            includeSchema: includeSchema,
            includeExamples: true,
            validateExamples: validateExamples);
    }
}

public sealed partial class DirectJsonParser : FormatParser
{
    private static readonly BlockTokenizerOptions TokenizerOptions = new()
    {
        OpenTagPattern = DirectJsonBlocks.OpenTagRegex,
        CloseTagPattern = DirectJsonBlocks.CloseTagRegex,
        PayloadStartPattern = ResponseBlockTokenizer.JsonPayloadStartRegex,
        StringDelimiters = new HashSet<char> { '"' },
        StripAdjacentBackticksAroundTags = true,
    };

    private readonly IReadOnlyList<A2uiCatalog> _catalogs;
    private readonly IReadOnlySet<string> _progressiveKeys;
    private readonly bool _bufferIncompleteComponents;
    private readonly DirectJsonDecompiler _decompiler;

    public DirectJsonParser(
        IEnumerable<A2uiCatalog> catalogs,
        IEnumerable<string>? progressiveKeys = null,
        bool bufferIncompleteComponents = false)
    {
        _catalogs = CatalogHelpers.CheckCatalogs(catalogs);
        _progressiveKeys = progressiveKeys is not null
            ? progressiveKeys.ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        _bufferIncompleteComponents = bufferIncompleteComponents;
        _decompiler = new DirectJsonDecompiler();
    }

    public override IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;
    public IReadOnlySet<string> ProgressiveKeys => _progressiveKeys;
    public bool BufferIncompleteComponents => _bufferIncompleteComponents;

    public override bool HasA2ui(string content) =>
        HasFormatContent(content, complete: true);

    public override bool HasFormatContent(string content, bool complete = false)
    {
        foreach (var part in Unwrap(content))
        {
            if (part.Part is RawA2uiPart && (!complete || part.IsFinal))
                return true;
        }
        return false;
    }

    public override IReadOnlyList<RawResponsePart> Unwrap(string content) =>
        ResponseBlockTokenizer.Tokenize(content, TokenizerOptions);

    public override string Wrap(IEnumerable<RawResponsePart> blocks)
    {
        var pieces = new List<string>();
        foreach (var block in blocks)
        {
            if (block.Part is TextPart tp)
            {
                pieces.Add(tp.Text);
            }
            else if (block.Part is RawA2uiPart rp)
            {
                pieces.Add($"{DirectJsonBlocks.OpenTag}\n{rp.A2uiRaw}\n{DirectJsonBlocks.CloseTag}");
            }
        }
        return string.Join("\n", pieces);
    }

    public override List<JsonObject> Compile(string formatContent, bool isFinal = true)
    {
        if (!isFinal)
        {
            throw new A2uiCompilationParseError($"The response ended inside an unclosed {DirectJsonBlocks.OpenTag} block.");
        }

        var messages = DirectJsonBlocks.ParseBlockMessages(formatContent);
        return MessageHelpers.ToMessageModels(messages);
    }

    public override string Decompile(IEnumerable<JsonObject> payload) =>
        _decompiler.Decompile(payload);

    public string WrapDecompiledBlocks(IEnumerable<string> blocks) =>
        _decompiler.WrapDecompiledBlocks(blocks);

    public override IReadOnlyList<ResponsePart> Extract(string content)
    {
        var result = new List<ResponsePart>();
        foreach (var raw in Unwrap(content))
        {
            if (raw.Part is TextPart tp)
            {
                result.Add(tp);
            }
            else if (raw.Part is RawA2uiPart rp)
            {
                if (!raw.IsFinal)
                {
                    throw new A2uiCompilationParseError(
                        $"Unclosed A2UI block: missing closing tag '{DirectJsonBlocks.CloseTag}'.",
                        rawContent: rp.A2uiRaw);
                }
                result.Add(new RawA2uiPart(DirectJsonBlocks.ParseBlockMessages(rp.A2uiRaw)));
            }
        }
        return result;
    }

    public override IReadOnlyList<ResponsePart> Parse(string content, RendererState? state = null) =>
        ParseResponse(content, wrapped: true, state: state);

    public override IReadOnlyList<ResponsePart> ParseResponse(
        string content,
        bool wrapped = true,
        RendererState? state = null) =>
        ParseResponseWithUnwrap(content, wrapped, state);

    public override ResponseStream OpenStream(
        bool wrapped = true,
        RendererState? state = null,
        string afterRejectedBlock = "end") =>
        new DirectJsonResponseStream(
            _catalogs,
            state,
            wrapped: wrapped,
            afterRejectedBlock: afterRejectedBlock,
            progressiveKeys: _progressiveKeys,
            bufferIncompleteComponents: _bufferIncompleteComponents);
}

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

    public override RendererState? State => _state;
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

public sealed class DirectJsonFormat : InferenceFormat
{
    public const string Name = "direct_json";

    private readonly IReadOnlyList<A2uiCatalog> _catalogs;
    private readonly IReadOnlyList<IReadOnlyList<JsonObject>>? _examples;
    private readonly IReadOnlyList<string>? _allowedMessages;
    private readonly IReadOnlySet<string> _progressiveKeys;
    private readonly bool _bufferIncompleteComponents;
    private readonly DirectJsonDecompiler _decompiler;
    private DirectJsonPromptGenerator? _promptGenerator;

    public DirectJsonFormat(
        IEnumerable<A2uiCatalog> catalogs,
        IEnumerable<IEnumerable<JsonObject>>? examples = null,
        IEnumerable<string>? allowedMessages = null,
        IEnumerable<string>? progressiveKeys = null,
        bool bufferIncompleteComponents = false,
        AgentCallableFunctions? agentConnectedFunctions = null)
    {
        _catalogs = CatalogHelpers.CheckCatalogs(catalogs);
        agentConnectedFunctions?.ValidateAgainstCatalogs(_catalogs);
        _examples = examples?.Select(t => (IReadOnlyList<JsonObject>)t.Select(m => (JsonObject)m.DeepClone()).ToList()).ToList();
        _allowedMessages = allowedMessages?.ToList();
        _progressiveKeys = progressiveKeys is not null
            ? progressiveKeys.ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        _bufferIncompleteComponents = bufferIncompleteComponents;
        _decompiler = new DirectJsonDecompiler(_catalogs);
    }

    public DirectJsonFormat(
        IEnumerable<A2uiCatalog> catalogs,
        AgentCallableFunctions? agentConnectedFunctions)
        : this(
            catalogs,
            examples: null,
            allowedMessages: null,
            progressiveKeys: null,
            bufferIncompleteComponents: false,
            agentConnectedFunctions: agentConnectedFunctions)
    {
    }

    public override IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;
    public IReadOnlyList<IReadOnlyList<JsonObject>>? Examples => _examples;
    public IReadOnlyList<string>? AllowedMessages => _allowedMessages;
    public IReadOnlySet<string> ProgressiveKeys => _progressiveKeys;
    public bool BufferIncompleteComponents => _bufferIncompleteComponents;

    public override PromptGenerator PromptGenerator =>
        _promptGenerator ??= new DirectJsonPromptGenerator(
            _catalogs,
            examples: _examples,
            allowedMessages: _allowedMessages,
            decompiler: _decompiler);

    public override FormatParser CreateParser() =>
        new DirectJsonParser(
            _catalogs,
            progressiveKeys: _progressiveKeys,
            bufferIncompleteComponents: _bufferIncompleteComponents);

    public override ResponseStream CreateResponseStream(RendererState? state = null) =>
        new DirectJsonResponseStream(
            _catalogs,
            state,
            progressiveKeys: _progressiveKeys,
            bufferIncompleteComponents: _bufferIncompleteComponents);

    public override string Decompile(IEnumerable<JsonObject> messages) =>
        _decompiler.Decompile(messages, includeTags: true);
}

public sealed class DirectJsonFormatFactory : InferenceFormatFactory
{
    private readonly IReadOnlyList<string>? _allowedMessages;
    private readonly IReadOnlySet<string> _progressiveKeys;
    private readonly bool _bufferIncompleteComponents;

    public DirectJsonFormatFactory(
        IEnumerable<string>? allowedMessages = null,
        IEnumerable<string>? progressiveKeys = null,
        bool bufferIncompleteComponents = false)
    {
        _allowedMessages = allowedMessages?.ToList();
        _progressiveKeys = progressiveKeys is not null
            ? progressiveKeys.ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        _bufferIncompleteComponents = bufferIncompleteComponents;
    }

    public IReadOnlyList<string>? AllowedMessages => _allowedMessages;
    public IReadOnlySet<string> ProgressiveKeys => _progressiveKeys;
    public bool BufferIncompleteComponents => _bufferIncompleteComponents;

    public override InferenceFormat CreateFormat(
        IReadOnlyList<A2uiCatalog> catalogs,
        IReadOnlyList<IReadOnlyList<JsonObject>>? examples = null) =>
        new DirectJsonFormat(
            catalogs,
            examples: examples,
            allowedMessages: _allowedMessages,
            progressiveKeys: _progressiveKeys,
            bufferIncompleteComponents: _bufferIncompleteComponents);
}
