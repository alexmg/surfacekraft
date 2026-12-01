using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Parser;

/// <summary>
/// A non-fatal A2UI error encountered while streaming an A2UI block.
/// </summary>
public sealed class ErrorPart : StreamPart
{
    public A2uiError Error { get; }

    public ErrorPart(A2uiError error)
    {
        Error = error;
    }
}
