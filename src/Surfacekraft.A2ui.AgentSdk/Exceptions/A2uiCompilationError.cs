
namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>Exception raised when compiling/parsing an A2UI format block fails.</summary>
public class A2uiCompilationError : A2uiError, IA2uiCompilationError
{
    /// <inheritdoc />
    public string RawContent { get; }

    /// <inheritdoc />
    public int? Line { get; }

    /// <inheritdoc />
    public int? Column { get; }

    /// <inheritdoc />
    public string? HelpMessage { get; }

    /// <summary>Initializes a new <see cref="A2uiCompilationError"/>.</summary>
    public A2uiCompilationError(
        string message,
        string rawContent = "",
        int? line = null,
        int? column = null,
        string? helpMessage = null,
        IReadOnlyList<object>? partialResults = null,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        Exception? innerException = null)
        : base(FormatCompilationMessage(message, line, column, helpMessage), details, innerException: innerException)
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

    internal static string FormatCompilationMessage(string message, int? line, int? column, string? helpMessage)
    {
        var parts = new List<string> { message };
        if (line is not null)
        {
            var loc = $"Line {line}";
            if (column is not null)
            {
                loc += $", Col {column}";
            }

            parts.Add(loc);
        }

        if (!string.IsNullOrEmpty(helpMessage))
        {
            parts.Add($"Help: {helpMessage}");
        }

        return string.Join(" - ", parts);
    }
}
