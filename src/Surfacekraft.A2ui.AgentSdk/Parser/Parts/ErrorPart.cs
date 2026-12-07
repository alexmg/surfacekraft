using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// A non-fatal A2UI error encountered while streaming an A2UI block.
/// </summary>
public sealed class ErrorPart : StreamPart
{
    /// <summary>
    /// Gets the non-fatal error produced while streaming an A2UI block.
    /// </summary>
    public A2uiError Error { get; }

    /// <summary>
    /// Initializes a new <see cref="ErrorPart"/> wrapping <paramref name="error"/>.
    /// </summary>
    public ErrorPart(A2uiError error)
    {
        Error = error;
    }
}
