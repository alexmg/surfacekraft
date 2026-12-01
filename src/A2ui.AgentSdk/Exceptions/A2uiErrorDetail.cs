
namespace A2ui.AgentSdk.Exceptions;

/// <summary>Detail object for structured validation errors and diagnostic details.</summary>
public sealed record A2uiErrorDetail
{
    public string Path { get; init; }
    public string Code { get; init; }
    public string Message { get; init; }
    public string? SurfaceId { get; init; }
    public int? Line { get; init; }
    public int? Column { get; init; }
    public string? Category { get; init; }

    public A2uiErrorDetail(
        string message,
        string? category = null,
        int? line = null,
        int? column = null)
    {
        Message = message;
        Category = category;
        Line = line;
        Column = column;
        Path = string.Empty;
        Code = category ?? "VALIDATION_FAILED";
    }

    public A2uiErrorDetail(
        string path,
        string code,
        string message,
        string? surfaceId = null,
        string? category = null,
        int? line = null,
        int? column = null)
    {
        Path = path;
        Code = code;
        Message = message;
        SurfaceId = surfaceId;
        Category = category;
        Line = line;
        Column = column;
    }

    public IReadOnlyDictionary<string, string> ToDict()
    {
        var res = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["path"] = Path,
            ["code"] = Code,
            ["message"] = Message,
        };
        if (SurfaceId is not null)
        {
            res["surfaceId"] = SurfaceId;
        }

        return res;
    }
}
