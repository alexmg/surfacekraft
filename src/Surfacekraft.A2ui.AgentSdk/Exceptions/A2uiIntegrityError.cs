
namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>Error thrown when layout graph integrity or relationship checks fail.</summary>
public class A2uiIntegrityError : A2uiValidationError
{
    /// <inheritdoc />
    public override string? DefaultCode => "INTEGRITY_ERROR";

    /// <summary>Initializes a new <see cref="A2uiIntegrityError"/>.</summary>
    public A2uiIntegrityError(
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
