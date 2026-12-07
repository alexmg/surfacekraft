using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// <see cref="AIContent"/> carrying the final <see cref="A2uiChatResult"/> at the end of a streamed response.
/// </summary>
public sealed class A2uiResultContent : AIContent
{
    /// <summary>Initializes a new <see cref="A2uiResultContent"/> wrapping <paramref name="result"/>.</summary>
    public A2uiResultContent(A2uiChatResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        Result = result;
    }

    /// <summary>Gets the final <see cref="A2uiChatResult"/> for the turn.</summary>
    public A2uiChatResult Result { get; }
}
