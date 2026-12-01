
namespace A2ui.AgentSdk.Exceptions;

/// <summary>Error thrown when accessing or mutating data model with invalid paths or types.</summary>
public class A2uiDataError : A2uiError
{
    public override string? DefaultCode => "DATA_ERROR";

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
