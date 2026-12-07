
namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>Error thrown for UI tree structural state errors.</summary>
public class A2uiStateError : A2uiError
{
    /// <inheritdoc />
    public override string? DefaultCode => "STATE_ERROR";

    /// <summary>Initializes a new <see cref="A2uiStateError"/>.</summary>
    public A2uiStateError(
        string message,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        string? code = null,
        string? path = null,
        string? surfaceId = null,
        string? functionCallId = null,
        Exception? innerException = null)
        : base(message, details, code, path, surfaceId, functionCallId, innerException)
    {
    }
}
