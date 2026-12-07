using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Parses complete LLM responses containing <c>&lt;a2ui&gt;</c> Express DSL blocks into A2UI response parts.
/// </summary>
public sealed class ExpressParser : FormatParser
{
    /// <summary>
    /// Default set of property keys whose string values may be emitted progressively during streaming (<c>"text"</c>).
    /// </summary>
    public static readonly IReadOnlySet<string> DefaultProgressiveKeys =
        new HashSet<string>(StringComparer.Ordinal) { "text" };

    private static readonly BlockTokenizerOptions TokenizerOptions = new()
    {
        OpenTagPattern = ExpressBlocks.OpenTagRegex,
        CloseTagPattern = ExpressBlocks.CloseTagRegex,
        PayloadStartPattern = ResponseBlockTokenizer.ExpressPayloadStartRegex,
        StringDelimiters = new HashSet<char> { '"' },
        SupportRawStringPrefix = true,
        SingleLineComments = ["#", "//", "--"],
        BlockComments = [("/*", "*/")],
        StripAdjacentBackticksAroundTags = false,
    };

    private readonly IReadOnlyList<A2uiCatalog> _catalogs;

    /// <summary>
    /// Gets the default surface identifier used when Express statements omit an explicit <c>surface(...)</c> directive.
    /// </summary>
    public string SurfaceId { get; }

    /// <summary>
    /// Gets the optional protocol version override configured for this parser.
    /// </summary>
    public string? Version { get; }

    /// <summary>
    /// Gets the property keys whose string values may be emitted progressively while streaming.
    /// </summary>
    public IReadOnlySet<string> ProgressiveKeys { get; }

    /// <summary>
    /// Gets the Express DSL compiler used to compile parsed blocks.
    /// </summary>
    public ExpressCompiler Compiler { get; }

    /// <summary>
    /// Initializes a new <see cref="ExpressParser"/> bound to the specified catalogs.
    /// </summary>
    /// <param name="catalogs">The catalogs supported by this parser.</param>
    /// <param name="compiler">Optional pre-configured <see cref="ExpressCompiler"/> instance.</param>
    /// <param name="surfaceId">Default surface identifier used when Express statements omit <c>surface(...)</c>.</param>
    /// <param name="version">Optional protocol version override.</param>
    /// <param name="progressiveKeys">Optional property keys whose string values may be emitted progressively while streaming.</param>
    public ExpressParser(
        IEnumerable<A2uiCatalog> catalogs,
        ExpressCompiler? compiler = null,
        string surfaceId = "main",
        string? version = null,
        IEnumerable<string>? progressiveKeys = null)
    {
        _catalogs = CatalogHelpers.CheckMixedCatalogs(catalogs);
        SurfaceId = surfaceId;
        Version = version;
        ProgressiveKeys = progressiveKeys is not null
            ? new HashSet<string>(progressiveKeys, StringComparer.Ordinal)
            : DefaultProgressiveKeys;
        Compiler = compiler ?? new ExpressCompiler(_catalogs, version);
    }

    /// <summary>
    /// Gets the catalogs bound to this parser.
    /// </summary>
    public override IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;

    /// <summary>
    /// Gets a value indicating that the Express parser supports incremental streaming.
    /// </summary>
    public override bool SupportsStreaming => true;

    /// <summary>
    /// Determines whether <paramref name="content"/> contains at least one complete <c>&lt;a2ui&gt;</c> block.
    /// </summary>
    /// <param name="content">The response text to inspect.</param>
    /// <returns><c>true</c> if a complete Express block is present; otherwise <c>false</c>.</returns>
    public override bool HasA2ui(string content) =>
        HasFormatContent(content, complete: true);

    /// <summary>
    /// Determines whether <paramref name="content"/> contains an Express block.
    /// </summary>
    /// <param name="content">The response text to inspect.</param>
    /// <param name="complete"><c>true</c> to require a closed block; <c>false</c> to also match unclosed blocks.</param>
    /// <returns><c>true</c> if a matching Express block is found; otherwise <c>false</c>.</returns>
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
    /// Splits <paramref name="content"/> into raw text segments and <c>&lt;a2ui&gt;</c> block payloads.
    /// </summary>
    /// <param name="content">The response text to tokenize.</param>
    /// <returns>The tokenized raw response parts.</returns>
    public override IReadOnlyList<RawResponsePart> Unwrap(string content) =>
        ResponseBlockTokenizer.Tokenize(content, TokenizerOptions);

    /// <summary>
    /// Wraps raw text and Express blocks back into a tagged response string.
    /// </summary>
    /// <param name="blocks">The raw response parts to join.</param>
    /// <returns>The combined response string with <c>&lt;a2ui&gt;</c> blocks tagged.</returns>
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
                pieces.Add($"{ExpressBlocks.OpenTag}\n{rp.A2uiRaw}\n{ExpressBlocks.CloseTag}");
            }
        }
        return string.Join("\n", pieces);
    }

    /// <summary>
    /// Compiles a single Express DSL block payload into canonical A2UI JSON message objects.
    /// </summary>
    /// <param name="formatContent">The Express DSL payload extracted from a block.</param>
    /// <param name="isFinal"><c>true</c> if the block is closed and complete; otherwise <c>false</c>.</param>
    /// <returns>The compiled A2UI message objects.</returns>
    public override List<JsonObject> Compile(string formatContent, bool isFinal = true)
    {
        try
        {
            return Compiler.Compile(formatContent, defaultSurfaceId: SurfaceId, version: Version, isFinal: isFinal);
        }
        catch (Exception ex) when (ex is not A2uiError)
        {
            throw WrapCompilationError(ex, formatContent);
        }
    }

    /// <summary>
    /// Decompiles A2UI JSON messages into untagged Express DSL text.
    /// </summary>
    /// <param name="payload">The A2UI messages to decompile.</param>
    /// <returns>The formatted Express DSL text.</returns>
    public override string Decompile(IEnumerable<JsonObject> payload) =>
        new ExpressDecompiler(_catalogs, Version).Decompile(payload, includeTags: false);

    /// <summary>
    /// Wraps one or more decompiled Express DSL blocks in <c>&lt;a2ui&gt;</c> sentinel tags.
    /// </summary>
    /// <param name="blocks">The decompiled Express DSL block strings.</param>
    /// <returns>The tagged Express DSL string.</returns>
    public string WrapDecompiledBlocks(IEnumerable<string> blocks) =>
        $"{ExpressBlocks.OpenTag}\n{string.Join("\n", blocks)}\n{ExpressBlocks.CloseTag}";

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
                        $"Unclosed A2UI block: missing closing tag '{ExpressBlocks.CloseTag}'.",
                        rawContent: rp.A2uiRaw);
                }
                var compiled = Compile(rp.A2uiRaw, isFinal: true);
                result.Add(new RawA2uiPart(MessageHelpers.ToMessageDicts(compiled)));
            }
        }
        return result;
    }

    /// <inheritdoc />
    public override IReadOnlyList<ResponsePart> Parse(string content, RendererState? state = null) =>
        ParseResponse(content, wrapped: true, state: state);

    /// <summary>
    /// Parses <paramref name="content"/> into text and validated A2UI parts, supporting wrapped or unwrapped Express input.
    /// </summary>
    /// <param name="content">The response or raw Express DSL content to parse.</param>
    /// <param name="wrapped"><c>true</c> if <paramref name="content"/> uses <c>&lt;a2ui&gt;</c> tags; <c>false</c> for raw Express DSL.</param>
    /// <param name="state">Optional renderer state to validate and update.</param>
    /// <returns>The parsed <see cref="TextPart"/> and <see cref="A2uiPart"/> items.</returns>
    public override IReadOnlyList<ResponsePart> ParseResponse(
        string content,
        bool wrapped = true,
        RendererState? state = null) =>
        ParseResponseWithUnwrap(content, wrapped, state);

    /// <summary>
    /// Opens a streaming parser for incremental Express DSL responses.
    /// </summary>
    /// <param name="wrapped"><c>true</c> when input is wrapped in <c>&lt;a2ui&gt;</c> tags; <c>false</c> for raw Express DSL.</param>
    /// <param name="state">Optional renderer state to update incrementally.</param>
    /// <param name="afterRejectedBlock">Error recovery mode after a rejected block (<c>"end"</c> or <c>"continue"</c>).</param>
    /// <returns>A new <see cref="ExpressResponseStream"/> instance.</returns>
    public override ResponseStream OpenStream(
        bool wrapped = true,
        RendererState? state = null,
        string afterRejectedBlock = "end") =>
        new ExpressResponseStream(
            _catalogs,
            state: state,
            parser: this,
            wrapped: wrapped,
            afterRejectedBlock: afterRejectedBlock,
            progressiveKeys: ProgressiveKeys);

    internal static A2uiError WrapCompilationError(Exception ex, string payload)
    {
        if (ex is A2uiError a2uiErr)
            return a2uiErr;
        if (ex is ExpressParseError pe)
            return new A2uiCompilationParseError(
                pe.Message,
                rawContent: payload,
                line: pe.Line,
                column: pe.Column,
                helpMessage: "Please correct the syntax error in your Express DSL.",
                innerException: pe);
        if (ex is ExpressValidationError ve)
            return new A2uiCompilationValidationError(
                ve.Message,
                rawContent: payload,
                helpMessage: "Please correct the syntax error in your Express DSL.",
                innerException: ve);
        return new A2uiCompilationError(
            $"Failed to compile A2UI block: {ex.Message}",
            rawContent: payload,
            innerException: ex);
    }
}
