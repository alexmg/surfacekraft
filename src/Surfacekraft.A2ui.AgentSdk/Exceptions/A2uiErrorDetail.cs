
namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>Detail object for structured validation errors and diagnostic details.</summary>
public sealed record A2uiErrorDetail
{
    /// <summary>Gets the JSON Pointer or field path where the error occurred.</summary>
    public string Path { get; init; }

    /// <summary>Gets the machine-readable error code.</summary>
    public string Code { get; init; }

    /// <summary>Gets the human-readable error message.</summary>
    public string Message { get; init; }

    /// <summary>Gets the surface identifier associated with the error, if any.</summary>
    public string? SurfaceId { get; init; }

    /// <summary>Gets the 1-based source line number, if available.</summary>
    public int? Line { get; init; }

    /// <summary>Gets the 1-based source column number, if available.</summary>
    public int? Column { get; init; }

    /// <summary>Gets the optional error category.</summary>
    public string? Category { get; init; }

    /// <summary>Initializes a new <see cref="A2uiErrorDetail"/> from a message and optional source location.</summary>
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

    /// <summary>Initializes a new <see cref="A2uiErrorDetail"/> with explicit path, code, and message.</summary>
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

    /// <summary>Converts this error detail to a string dictionary containing <c>path</c>, <c>code</c>, <c>message</c>, and optional <c>surfaceId</c>.</summary>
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
