using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;

/// <summary>
/// Parses complete LLM responses containing <c>&lt;a2ui-json&gt;</c> blocks into A2UI response parts.
/// </summary>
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

    /// <summary>
    /// Initializes a new <see cref="DirectJsonParser"/> bound to the specified catalogs.
    /// </summary>
    /// <param name="catalogs">The catalogs used for schema validation and streaming configuration.</param>
    /// <param name="progressiveKeys">Optional property keys whose string values may be emitted progressively while streaming.</param>
    /// <param name="bufferIncompleteComponents"><c>true</c> to hold back incomplete component objects until closed during streaming.</param>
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

    /// <summary>
    /// Gets the catalogs bound to this parser.
    /// </summary>
    public override IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;

    /// <summary>
    /// Gets the property keys whose string values may be emitted progressively while streaming.
    /// </summary>
    public IReadOnlySet<string> ProgressiveKeys => _progressiveKeys;

    /// <summary>
    /// Gets a value indicating whether incomplete component objects are buffered until closed during streaming.
    /// </summary>
    public bool BufferIncompleteComponents => _bufferIncompleteComponents;

    /// <summary>
    /// Determines whether <paramref name="content"/> contains at least one complete <c>&lt;a2ui-json&gt;</c> block.
    /// </summary>
    /// <param name="content">The response text to inspect.</param>
    /// <returns><c>true</c> if a complete Direct JSON block is present; otherwise <c>false</c>.</returns>
    public override bool HasA2ui(string content) =>
        HasFormatContent(content, complete: true);

    /// <summary>
    /// Determines whether <paramref name="content"/> contains a Direct JSON block.
    /// </summary>
    /// <param name="content">The response text to inspect.</param>
    /// <param name="complete"><c>true</c> to require a closed block; <c>false</c> to also match unclosed blocks.</param>
    /// <returns><c>true</c> if a matching Direct JSON block is found; otherwise <c>false</c>.</returns>
    public override bool HasFormatContent(string content, bool complete = false)
    {
        foreach (var part in Unwrap(content))
        {
            if (part.Part is RawA2uiPart && (!complete || part.IsFinal))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Splits <paramref name="content"/> into raw text segments and <c>&lt;a2ui-json&gt;</c> block payloads.
    /// </summary>
    /// <param name="content">The response text to tokenize.</param>
    /// <returns>The tokenized raw response parts.</returns>
    public override IReadOnlyList<RawResponsePart> Unwrap(string content) =>
        ResponseBlockTokenizer.Tokenize(content, TokenizerOptions);

    /// <summary>
    /// Wraps raw text and Direct JSON blocks back into a tagged response string.
    /// </summary>
    /// <param name="blocks">The raw response parts to join.</param>
    /// <returns>The combined response string with <c>&lt;a2ui-json&gt;</c> blocks tagged.</returns>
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

    /// <summary>
    /// Parses a single Direct JSON block payload into canonical A2UI JSON message objects.
    /// </summary>
    /// <param name="formatContent">The JSON payload extracted from a block.</param>
    /// <param name="isFinal"><c>true</c> if the block is closed and complete; otherwise <c>false</c>.</param>
    /// <returns>The compiled A2UI message objects.</returns>
    public override List<JsonObject> Compile(string formatContent, bool isFinal = true)
    {
        if (!isFinal)
        {
            throw new A2uiCompilationParseError($"The response ended inside an unclosed {DirectJsonBlocks.OpenTag} block.");
        }

        var messages = DirectJsonBlocks.ParseBlockMessages(formatContent);
        return MessageHelpers.ToMessageModels(messages);
    }

    /// <summary>
    /// Decompiles A2UI JSON messages into an untagged Direct JSON array string.
    /// </summary>
    /// <param name="payload">The A2UI messages to format.</param>
    /// <returns>The formatted JSON string.</returns>
    public override string Decompile(IEnumerable<JsonObject> payload) =>
        _decompiler.Decompile(payload);

    /// <summary>
    /// Wraps one or more decompiled Direct JSON blocks in <c>&lt;a2ui-json&gt;</c> sentinel tags.
    /// </summary>
    /// <param name="blocks">The decompiled JSON block strings.</param>
    /// <returns>The tagged Direct JSON string.</returns>
    public string WrapDecompiledBlocks(IEnumerable<string> blocks) =>
        _decompiler.WrapDecompiledBlocks(blocks);

    /// <inheritdoc />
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

    /// <inheritdoc />
    public override IReadOnlyList<ResponsePart> Parse(string content, RendererState? state = null) =>
        ParseResponse(content, wrapped: true, state: state);

    /// <summary>
    /// Parses <paramref name="content"/> into text and validated A2UI parts, supporting wrapped or unwrapped input.
    /// </summary>
    /// <param name="content">The response or raw JSON content to parse.</param>
    /// <param name="wrapped"><c>true</c> if <paramref name="content"/> uses <c>&lt;a2ui-json&gt;</c> tags; <c>false</c> for raw JSON.</param>
    /// <param name="state">Optional renderer state to validate and update.</param>
    /// <returns>The parsed <see cref="TextPart"/> and <see cref="A2uiPart"/> items.</returns>
    public override IReadOnlyList<ResponsePart> ParseResponse(
        string content,
        bool wrapped = true,
        RendererState? state = null) =>
        ParseResponseWithUnwrap(content, wrapped, state);

    /// <summary>
    /// Opens a streaming parser for incremental Direct JSON responses.
    /// </summary>
    /// <param name="wrapped"><c>true</c> when input is wrapped in <c>&lt;a2ui-json&gt;</c> tags; <c>false</c> for raw JSON.</param>
    /// <param name="state">Optional renderer state to update incrementally.</param>
    /// <param name="afterRejectedBlock">Error recovery mode after a rejected block (<c>"end"</c> or <c>"continue"</c>).</param>
    /// <returns>A new <see cref="DirectJsonResponseStream"/> instance.</returns>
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
