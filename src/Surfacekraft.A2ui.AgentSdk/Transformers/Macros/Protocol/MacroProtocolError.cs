using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>Protocol-level macro violation that always propagates regardless of <see cref="MacroErrorPolicy"/>.</summary>
internal sealed class MacroProtocolError : A2uiValidationError
{
    public MacroProtocolError(string message, Exception? innerException = null)
        : base(message, innerException: innerException)
    {
    }
}
