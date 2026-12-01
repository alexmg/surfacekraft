using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Utils;

namespace A2ui.AgentSdk.Parser;

/// <summary>
/// Parses a complete LLM response for one inference format.
/// </summary>
public abstract class FormatParser
{
    public virtual IReadOnlyList<A2uiCatalog> Catalogs => [];
    public virtual bool SupportsStreaming => true;

    public abstract bool HasA2ui(string content);

    public virtual bool HasFormatContent(string content, bool complete = false) =>
        HasA2ui(content);

    public virtual IReadOnlyList<RawResponsePart> Unwrap(string content) =>
        string.IsNullOrEmpty(content)
            ? []
            : [new RawResponsePart(new TextPart(content), IsFinal: true)];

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

    public virtual List<JsonObject> Compile(string formatContent, bool isFinal = true) =>
        throw new NotSupportedException($"{GetType().Name} does not support direct block compilation.");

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

    public virtual IReadOnlyList<ResponsePart> ParseResponse(
        string content,
        bool wrapped = true,
        RendererState? state = null) =>
        Parse(content, state);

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

    public abstract ResponseStream OpenStream(
        bool wrapped = true,
        RendererState? state = null,
        string afterRejectedBlock = "end");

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
