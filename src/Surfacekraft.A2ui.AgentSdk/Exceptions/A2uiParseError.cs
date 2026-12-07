
namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>Error thrown when A2UI JSON or DSL parsing fails.</summary>
public class A2uiParseError : A2uiError
{
    /// <summary>Gets the 1-based source line number where parsing failed, if known.</summary>
    public int? Line { get; }

    /// <summary>Gets the 1-based source column number where parsing failed, if known.</summary>
    public int? Column { get; }

    /// <summary>Initializes a new <see cref="A2uiParseError"/>.</summary>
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
