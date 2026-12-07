
namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// Context passed to <see cref="A2uiChatClientOptions.RetryPromptBuilder"/> after a compilation or validation failure.
/// </summary>
public sealed record A2uiRetryPromptContext(
    A2uiInferenceFormat Format,
    string SurfaceId,
    string ErrorMessage,
    string RawReply,
    int FailedAttempt,
    int NextAttempt);
