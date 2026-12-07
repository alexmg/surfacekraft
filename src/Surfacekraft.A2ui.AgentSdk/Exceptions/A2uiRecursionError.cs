
namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>Error thrown when recursive or traversal limits are exceeded.</summary>
public class A2uiRecursionError : A2uiValidationError
{
    /// <inheritdoc />
    public override string? DefaultCode => "RECURSION_LIMIT_EXCEEDED";

    /// <summary>Initializes a new <see cref="A2uiRecursionError"/>.</summary>
    public A2uiRecursionError(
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
