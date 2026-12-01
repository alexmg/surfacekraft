using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;
using A2ui.AgentSdk.InferenceFormats.Shared;
using A2ui.AgentSdk.Parser;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Utils;

namespace A2ui.AgentSdk.InferenceFormats.Express;

public sealed class ExpressParser : FormatParser
{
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
    public string SurfaceId { get; }
    public string? Version { get; }
    public IReadOnlySet<string> ProgressiveKeys { get; }
    public ExpressCompiler Compiler { get; }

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

    public override IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;
    public override bool SupportsStreaming => true;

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
                pieces.Add($"{ExpressBlocks.OpenTag}\n{rp.A2uiRaw}\n{ExpressBlocks.CloseTag}");
            }
        }
        return string.Join("\n", pieces);
    }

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

    public override string Decompile(IEnumerable<JsonObject> payload) =>
        new ExpressDecompiler(_catalogs, Version).Decompile(payload, includeTags: false);

    public string WrapDecompiledBlocks(IEnumerable<string> blocks) =>
        $"{ExpressBlocks.OpenTag}\n{string.Join("\n", blocks)}\n{ExpressBlocks.CloseTag}";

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
