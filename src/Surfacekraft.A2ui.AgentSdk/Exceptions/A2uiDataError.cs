
namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>Error thrown when accessing or mutating data model with invalid paths or types.</summary>
public class A2uiDataError : A2uiError
{
    /// <inheritdoc />
    public override string? DefaultCode => "DATA_ERROR";

    /// <summary>Initializes a new <see cref="A2uiDataError"/>.</summary>
    public A2uiDataError(
        string message,
        string? path = null,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        string? code = null,
        string? surfaceId = null,
        string? functionCallId = null,
        Exception? innerException = null)
        : base(message, details, code, path, surfaceId, functionCallId, innerException)
    {
    }
}
