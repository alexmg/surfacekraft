using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;
using A2ui.AgentSdk.InferenceFormats.Shared;
using A2ui.AgentSdk.Parser;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Utils;

namespace A2ui.AgentSdk.InferenceFormats.DirectJson;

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
