
namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>Error thrown when A2UI payload validation fails against a catalog schema.</summary>
public class A2uiValidationError : A2uiError
{
    /// <inheritdoc />
    public override string? DefaultCode => "VALIDATION_FAILED";

    /// <summary>Initializes a new <see cref="A2uiValidationError"/>.</summary>
    public A2uiValidationError(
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
