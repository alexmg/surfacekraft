using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// Well-known <see cref="AdditionalPropertiesDictionary"/> keys used by <see cref="A2uiChatClient"/>.
/// </summary>
public static class A2uiChatProperties
{
    /// <summary>
    /// Key in <see cref="ChatOptions.AdditionalProperties"/> holding per-request <see cref="A2uiChatRequestOptions"/>.
    /// </summary>
    public const string RequestOptionsKey = "a2ui.request_options";

    /// <summary>
    /// Key in <see cref="ChatResponse.AdditionalProperties"/> and <see cref="ChatResponseUpdate.AdditionalProperties"/>
    /// holding the final <see cref="A2uiChatResult"/>.
    /// </summary>
    public const string ResultKey = "a2ui.result";
}
