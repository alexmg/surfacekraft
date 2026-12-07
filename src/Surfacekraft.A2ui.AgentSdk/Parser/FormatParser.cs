using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// Parses a complete LLM response for one inference format.
/// </summary>
public abstract class FormatParser
{
    /// <summary>
    /// Gets the catalogs used by this parser for validation and compilation.
    /// </summary>
    public virtual IReadOnlyList<A2uiCatalog> Catalogs => [];

    /// <summary>
    /// Gets a value indicating whether this parser supports incremental streaming via <see cref="OpenStream"/>.
    /// </summary>
    public virtual bool SupportsStreaming => true;

    /// <summary>
    /// Determines whether <paramref name="content"/> contains any A2UI content in this format.
    /// </summary>
    public abstract bool HasA2ui(string content);

    /// <summary>
    /// Determines whether <paramref name="content"/> contains recognizable format content, optionally requiring completeness.
    /// </summary>
    public virtual bool HasFormatContent(string content, bool complete = false) =>
        HasA2ui(content);

    /// <summary>
    /// Unwraps <paramref name="content"/> into alternating raw text and A2UI block parts without compiling them.
    /// </summary>
    public virtual IReadOnlyList<RawResponsePart> Unwrap(string content) =>
        string.IsNullOrEmpty(content)
            ? []
            : [new RawResponsePart(new TextPart(content), IsFinal: true)];

    /// <summary>
    /// Wraps raw response blocks back into a single formatted response string.
    /// </summary>
    public virtual string Wrap(IEnumerable<RawResponsePart> blocks)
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
                pieces.Add(rp.A2uiRaw);
            }
        }
        return string.Join("\n", pieces);
    }

    /// <summary>
    /// Compiles a single unwrapped format block into canonical A2UI JSON message objects.
    /// </summary>
    public virtual List<JsonObject> Compile(string formatContent, bool isFinal = true) =>
        throw new NotSupportedException($"{GetType().Name} does not support direct block compilation.");

    /// <summary>
    /// Decompiles canonical A2UI JSON message objects back into this parser's format text.
    /// </summary>
    public virtual string Decompile(IEnumerable<JsonObject> payload) =>
        throw new NotSupportedException($"{GetType().Name} does not support decompilation.");

    /// <summary>
    /// Extracts A2UI blocks from <paramref name="content"/> without catalog or topology checks.
    /// </summary>
    public abstract IReadOnlyList<ResponsePart> Extract(string content);

    /// <summary>
    /// Parses <paramref name="content"/> into <see cref="TextPart"/> and <see cref="A2uiPart"/> items,
    /// validating against <paramref name="state"/> (or a fresh <see cref="RendererState"/>).
    /// </summary>
    public abstract IReadOnlyList<ResponsePart> Parse(string content, RendererState? state = null);

    /// <summary>
    /// Parses either wrapped response text or a bare format payload into validated response parts.
    /// </summary>
    public virtual IReadOnlyList<ResponsePart> ParseResponse(
        string content,
        bool wrapped = true,
        RendererState? state = null) =>
        Parse(content, state);

    /// <summary>
    /// Compiles a single format block, validates its messages against <paramref name="state"/>, and returns normalized messages and touched surface IDs.
    /// </summary>
    protected virtual (List<JsonObject> Messages, IReadOnlyList<string> Touched) ApplyBlock(
        string formatContent,
        bool isFinal,
        RendererState state)
    {
        List<JsonObject> messages;
        try
        {
            messages = Compile(formatContent, isFinal: isFinal);
        }
        catch (A2uiError)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new A2uiCompilationError(
                $"Failed to compile A2UI block: {ex.Message}",
                rawContent: formatContent,
                innerException: ex);
        }

        var touched = state.Apply(messages);
        return (MessageHelpers.ToMessageModels(messages), touched);
    }

    /// <summary>
    /// Executes wrapped or unwrapped parsing inside a <see cref="RendererState"/> transaction and verifies surface topology.
    /// </summary>
    protected IReadOnlyList<ResponsePart> ParseResponseWithUnwrap(
        string content,
        bool wrapped,
        RendererState? state)
    {
        var target = state ?? new RendererState(Catalogs);
        var responseParts = new List<ResponsePart>();
        var touched = new Dictionary<string, bool>(StringComparer.Ordinal);
        var incomplete = new HashSet<string>(StringComparer.Ordinal);

        target.RunInTransaction(() =>
        {
            try
            {
                var rawParts = wrapped
                    ? Unwrap(content)
                    : [new RawResponsePart(new RawA2uiPart(content), IsFinal: true)];

                foreach (var rawPart in rawParts)
                {
                    if (rawPart.Part is TextPart tp)
                    {
                        responseParts.Add(tp);
                    }
                    else if (rawPart.Part is RawA2uiPart rp)
                    {
                        var (messages, blockTouched) = ApplyBlock(rp.A2uiRaw, rawPart.IsFinal, target);
                        responseParts.Add(new A2uiPart(messages));
                        foreach (var sid in blockTouched)
                        {
                            touched[sid] = true;
                            if (!rawPart.IsFinal)
                                incomplete.Add(sid);
                        }
                    }
                }
            }
            catch (A2uiError ex)
            {
                ex.PartialResults = responseParts.Cast<object>().ToList();
                throw;
            }

            try
            {
                var complete = touched.Keys.Where(s => !incomplete.Contains(s)).ToList();
                if (complete.Count > 0)
                    target.CheckTopology(complete);
            }
            catch (A2uiError ex)
            {
                ex.PartialResults = responseParts.Where(p => p is TextPart).Cast<object>().ToList();
                throw;
            }

            target.MarkChecked(incomplete);
        });

        return responseParts;
    }

    /// <summary>
    /// Opens an incremental stream parser for this format.
    /// </summary>
    public abstract ResponseStream OpenStream(
        bool wrapped = true,
        RendererState? state = null,
        string afterRejectedBlock = "end");

    /// <summary>
    /// Parses <paramref name="content"/> and returns a flat list of all extracted A2UI message objects.
    /// </summary>
    public IReadOnlyList<JsonObject> ParseToMessages(string content, RendererState? state = null)
    {
        var messages = new List<JsonObject>();
        foreach (var part in Parse(content, state))
        {
            if (part is A2uiPart a2uiPart)
            {
                messages.AddRange(a2uiPart.A2ui);
            }
        }

        return messages;
    }
}
