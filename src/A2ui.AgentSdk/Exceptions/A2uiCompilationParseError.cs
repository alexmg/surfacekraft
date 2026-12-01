
namespace A2ui.AgentSdk.Exceptions;

/// <summary>Raised when a format block cannot be read at all.</summary>
public sealed class A2uiCompilationParseError : A2uiParseError, IA2uiCompilationError
{
    public string RawContent { get; }
    public string? HelpMessage { get; }

    public A2uiCompilationParseError(
        string message,
        string rawContent = "",
        int? line = null,
        int? column = null,
        string? helpMessage = null,
        IReadOnlyList<object>? partialResults = null,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        Exception? innerException = null)
        : base(A2uiCompilationError.FormatCompilationMessage(message, line, column, helpMessage), line, column, details, innerException: innerException)
    {
        RawContent = rawContent;
        HelpMessage = helpMessage;
        if (partialResults is not null)
        {
            PartialResults = partialResults;
        }
    }
}
