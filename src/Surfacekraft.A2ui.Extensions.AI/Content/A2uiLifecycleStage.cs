
namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// Lifecycle stages emitted by <see cref="A2uiChatClient"/> via <see cref="A2uiLifecycleContent"/>.
/// </summary>
public enum A2uiLifecycleStage
{
    /// <summary>An inference attempt has started.</summary>
    AttemptStarted,

    /// <summary>The first response chunk was received from the inner chat client.</summary>
    FirstToken,

    /// <summary>Compilation or schema validation failed for the current attempt.</summary>
    ValidationFailed,

    /// <summary>The client is falling back from Express to DirectJson after exhausting Express retries.</summary>
    FallbackToDirectJson,

    /// <summary>A2UI generation completed and validated successfully.</summary>
    Completed,

    /// <summary>A2UI generation failed after exhausting retries and any fallback.</summary>
    Failed,
}
