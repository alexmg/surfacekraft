
namespace A2ui.AgentSdk.InferenceFormats.Express;

public class ExpressParseError : ExpressError
{
    public int? Line { get; }
    public int? Column { get; }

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
