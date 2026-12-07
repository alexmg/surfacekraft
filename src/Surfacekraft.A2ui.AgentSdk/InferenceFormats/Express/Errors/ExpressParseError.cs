
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Exception raised when Express DSL source text fails lexical or syntactic parsing.
/// </summary>
public class ExpressParseError : ExpressError
{
    /// <summary>
    /// Gets the 1-based line number where the syntax error occurred, if known.
    /// </summary>
    public int? Line { get; }

    /// <summary>
    /// Gets the 0-based column offset where the syntax error occurred, if known.
    /// </summary>
    public int? Column { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressParseError"/> class.
    /// </summary>
    /// <param name="message">The parse error description.</param>
    /// <param name="line">Optional 1-based line number where the error occurred.</param>
    /// <param name="column">Optional 0-based column offset where the error occurred.</param>
    /// <param name="innerException">Optional inner exception that caused this error.</param>
    public ExpressParseError(string message, int? line = null, int? column = null, Exception? innerException = null)
        : base(FormatMessage(message, line, column), innerException)
    {
        Line = line;
        Column = column;
    }

    private static string FormatMessage(string message, int? line, int? column)
    {
        if (line.HasValue && column.HasValue)
            return $"Line {line.Value}:{column.Value} - {message}";
        return message;
    }
}
