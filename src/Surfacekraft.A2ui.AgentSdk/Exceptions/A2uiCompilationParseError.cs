
namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>Raised when a format block cannot be read at all.</summary>
public sealed class A2uiCompilationParseError : A2uiParseError, IA2uiCompilationError
{
    /// <inheritdoc />
    public string RawContent { get; }

    /// <inheritdoc />
    public string? HelpMessage { get; }

    /// <summary>Initializes a new <see cref="A2uiCompilationParseError"/>.</summary>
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
