
namespace A2ui.Extensions.AI;

/// <summary>
/// Lifecycle stages emitted by <see cref="A2uiChatClient"/> via <see cref="A2uiLifecycleContent"/>.
/// </summary>
public enum A2uiLifecycleStage
{
    AttemptStarted,
    FirstToken,
    ValidationFailed,
    FallbackToDirectJson,
    Completed,
    Failed,
}
