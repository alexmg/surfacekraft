
namespace A2ui.AgentSdk.Exceptions;

/// <summary>Error thrown when A2UI JSON or DSL parsing fails.</summary>
public class A2uiParseError : A2uiError
{
    public int? Line { get; }
    public int? Column { get; }

    public A2uiParseError(
        string message,
        int? line = null,
        int? column = null,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        string? code = null,
        string? path = null,
        string? surfaceId = null,
        string? functionCallId = null,
        Exception? innerException = null)
        : base(message, details, code, path, surfaceId, functionCallId, innerException)
    {
        Line = line;
        Column = column;
    }
}
