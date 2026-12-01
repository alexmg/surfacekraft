using A2ui.AgentSdk.Utils;

namespace A2ui.AgentSdk.Parser;

/// <summary>
/// Incrementally parses a chunked LLM response for one inference format.
/// </summary>
public abstract class ResponseStream
{
    public virtual RendererState? State => null;
    public virtual bool IsInBlock => false;

    public abstract IReadOnlyList<StreamPart> Append(string chunk);
    public abstract IReadOnlyList<StreamPart> FinalizeStream();

    public virtual IReadOnlyList<StreamPart> Feed(string chunk) => Append(chunk);
    public virtual IReadOnlyList<StreamPart> Close() => FinalizeStream();
}
