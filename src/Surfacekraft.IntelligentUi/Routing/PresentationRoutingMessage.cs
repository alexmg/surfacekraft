namespace Surfacekraft.IntelligentUi;

/// <summary>
/// A single sanitized conversation turn passed to an <see cref="IPresentationRouter"/>.
/// </summary>
/// <param name="Role">Normalized role (<c>"human"</c> or <c>"ai"</c>).</param>
/// <param name="Content">Truncated plain-text message content (no secrets or raw tool outputs).</param>
public sealed record PresentationRoutingMessage(string Role, string Content);
