
namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>Raised when a readable format block says something the catalog refuses.</summary>
public sealed class A2uiCompilationValidationError : A2uiValidationError, IA2uiCompilationError
{
    /// <inheritdoc />
    public string RawContent { get; }

    /// <inheritdoc />
    public int? Line { get; }

    /// <inheritdoc />
    public int? Column { get; }

    /// <inheritdoc />
    public string? HelpMessage { get; }

    /// <summary>Initializes a new <see cref="A2uiCompilationValidationError"/>.</summary>
    public A2uiCompilationValidationError(
        string message,
        string rawContent = "",
        int? line = null,
        int? column = null,
        string? helpMessage = null,
        IReadOnlyList<object>? partialResults = null,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        string? code = null,
        string? path = null,
        string? surfaceId = null,
        Exception? innerException = null)
        : base(A2uiCompilationError.FormatCompilationMessage(message, line, column, helpMessage), details, code: code, path: path, surfaceId: surfaceId, innerException: innerException)
    {
        RawContent = rawContent;
        Line = line;
        Column = column;
        HelpMessage = helpMessage;
        if (partialResults is not null)
        {
            PartialResults = partialResults;
        }
    }
}
