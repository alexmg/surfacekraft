using Microsoft.Extensions.AI;

namespace A2ui.Extensions.AI;

/// <summary>
/// <see cref="AIContent"/> carrying the final <see cref="A2uiChatResult"/> at the end of a streamed response.
/// </summary>
public sealed class A2uiResultContent : AIContent
{
    public A2uiResultContent(A2uiChatResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        Result = result;
    }

    public A2uiChatResult Result { get; }
}
