using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>Error handling policy when expanding a macro fails at runtime.</summary>
public enum MacroErrorPolicy
{
    /// <summary>Log the error and retain the unexpanded component so valid siblings still expand.</summary>
    Passthrough,

    /// <summary>Throw <see cref="A2uiValidationError"/> immediately so retry/validation loops can catch it.</summary>
    Raise,
}
