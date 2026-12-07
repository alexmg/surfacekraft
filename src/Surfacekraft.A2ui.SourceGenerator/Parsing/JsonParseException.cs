
namespace Surfacekraft.A2ui.SourceGenerator.Parsing;

internal sealed class JsonParseException : Exception
{
    public JsonParseException(string message, int line, int column)
        : base($"{message} (line {line}, column {column})")
    {
        Line = line;
        Column = column;
    }

    public int Line { get; }
    public int Column { get; }
}
