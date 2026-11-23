using System.Text.RegularExpressions;
using A2UI.AgentSdk.Schema;

namespace A2UI.AgentSdk.Exceptions;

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

/// <summary>Interface for compilation errors thrown by A2UI format compilers.</summary>
public interface IA2uiCompilationError
{
    string RawContent { get; }
    int? Line { get; }
    int? Column { get; }
    string? HelpMessage { get; }
}

/// <summary>Base class for all A2UI-related errors.</summary>
public abstract class A2uiError : InvalidOperationException
{
    private static readonly HashSet<string> PassthroughDetailCodes = new(StringComparer.Ordinal)
    {
        "UNALLOWED_PARENT",
        "UNALLOWED_CHILD",
        "INVALID_FUNCTION_CALL",
        "INVALID_RESERVED_KEY",
    };

    public virtual string? DefaultCode => null;
    public string? Code { get; set; }
    public string? Path { get; set; }
    public string? SurfaceId { get; set; }
    public string? FunctionCallId { get; set; }
    public IReadOnlyList<A2uiErrorDetail> Details { get; set; }
    public IReadOnlyList<object> PartialResults { get; set; } = [];

    protected A2uiError(
        string message,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        string? code = null,
        string? path = null,
        string? surfaceId = null,
        string? functionCallId = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        var inputDetails = details ?? [];
        var firstDetail = inputDetails.Count > 0 ? inputDetails[0] : null;
        var resolvedCode = code;
        if (resolvedCode is null)
        {
            if (firstDetail is not null && PassthroughDetailCodes.Contains(firstDetail.Code))
            {
                resolvedCode = firstDetail.Code;
            }
            else
            {
                resolvedCode = DefaultCode;
            }
        }

        Code = resolvedCode;
        var resolvedPath = path ?? (firstDetail is not null && !string.IsNullOrEmpty(firstDetail.Path) ? firstDetail.Path : null);
        Path = !string.IsNullOrEmpty(resolvedPath) ? PayloadValidator.ToJsonPointer(resolvedPath) : (resolvedPath == "" ? "" : null);
        SurfaceId = surfaceId ?? firstDetail?.SurfaceId;
        FunctionCallId = functionCallId;

        var mappedDetails = new List<A2uiErrorDetail>(inputDetails.Count);
        foreach (var d in inputDetails)
        {
            var mappedSurfaceId = d.SurfaceId ?? SurfaceId;
            mappedDetails.Add(d with { SurfaceId = mappedSurfaceId });
        }

        Details = mappedDetails;
    }

    public void AttachSurfaceId(string? surfaceId)
    {
        if (string.IsNullOrEmpty(SurfaceId) && !string.IsNullOrEmpty(surfaceId))
        {
            SurfaceId = surfaceId;
        }

        if (!string.IsNullOrEmpty(surfaceId) && Details.Count > 0 && Details.Any(d => string.IsNullOrEmpty(d.SurfaceId)))
        {
            Details = Details.Select(d => string.IsNullOrEmpty(d.SurfaceId) ? d with { SurfaceId = surfaceId } : d).ToList();
        }
    }
}

/// <summary>Error thrown when A2UI JSON or DSL parsing fails.</summary>
public class A2uiParseError : A2uiError
{
    public int? Line { get; }
    public int? Column { get; }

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

/// <summary>Error thrown when A2UI payload validation fails against a catalog schema.</summary>
public class A2uiValidationError : A2uiError
{
    public override string? DefaultCode => "VALIDATION_FAILED";

    public A2uiValidationError(
        string message,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        string? code = null,
        string? path = null,
        string? surfaceId = null,
        string? functionCallId = null,
        Exception? innerException = null)
        : base(message, details, code, path, surfaceId, functionCallId, innerException)
    {
    }
}

/// <summary>Error thrown when a catalog configuration or loading error occurs.</summary>
public class A2uiCatalogError : A2uiError
{
    public override string? DefaultCode => "CATALOG_NOT_FOUND";
    public string? CatalogId { get; }

    public A2uiCatalogError(
        string message,
        string? catalogId = null,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        string? code = null,
        string? path = null,
        string? surfaceId = null,
        string? functionCallId = null,
        Exception? innerException = null)
        : base(message, details, code, path, surfaceId, functionCallId, innerException)
    {
        CatalogId = catalogId;
    }
}

/// <summary>Error thrown for UI tree structural state errors.</summary>
public class A2uiStateError : A2uiError
{
    public override string? DefaultCode => "STATE_ERROR";

    public A2uiStateError(
        string message,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        string? code = null,
        string? path = null,
        string? surfaceId = null,
        string? functionCallId = null,
        Exception? innerException = null)
        : base(message, details, code, path, surfaceId, functionCallId, innerException)
    {
    }
}

/// <summary>Error thrown when layout graph integrity or relationship checks fail.</summary>
public class A2uiIntegrityError : A2uiValidationError
{
    public override string? DefaultCode => "INTEGRITY_ERROR";

    public A2uiIntegrityError(
        string message,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        string? code = null,
        string? path = null,
        string? surfaceId = null,
        string? functionCallId = null,
        Exception? innerException = null)
        : base(message, details, code, path, surfaceId, functionCallId, innerException)
    {
    }
}

/// <summary>Error thrown when recursive or traversal limits are exceeded.</summary>
public class A2uiRecursionError : A2uiValidationError
{
    public override string? DefaultCode => "RECURSION_LIMIT_EXCEEDED";

    public A2uiRecursionError(
        string message,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        string? code = null,
        string? path = null,
        string? surfaceId = null,
        string? functionCallId = null,
        Exception? innerException = null)
        : base(message, details, code, path, surfaceId, functionCallId, innerException)
    {
    }
}

/// <summary>Error thrown when accessing or mutating data model with invalid paths or types.</summary>
public class A2uiDataError : A2uiError
{
    public override string? DefaultCode => "DATA_ERROR";

    public A2uiDataError(
        string message,
        string? path = null,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        string? code = null,
        string? surfaceId = null,
        string? functionCallId = null,
        Exception? innerException = null)
        : base(message, details, code, path, surfaceId, functionCallId, innerException)
    {
    }
}

/// <summary>Error thrown when parsing or evaluating expressions and functions.</summary>
public class A2uiExpressionError : A2uiError
{
    public override string? DefaultCode => "EXPRESSION_ERROR";
    public string? Expression { get; }

    public A2uiExpressionError(
        string message,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        string? expression = null,
        string? code = null,
        string? path = null,
        string? surfaceId = null,
        string? functionCallId = null,
        Exception? innerException = null)
        : base(message, details, code, path, surfaceId, functionCallId, innerException)
    {
        Expression = expression;
    }
}

/// <summary>RPC error codes matching A2UI protocol specification.</summary>
public static class RpcErrorCodes
{
    public const string InvalidFunctionCall = "INVALID_FUNCTION_CALL";
    public const string InvalidArguments = "INVALID_ARGUMENTS";
    public const string ExecutionError = "EXECUTION_ERROR";
    public const string ExecutionFailed = "EXECUTION_FAILED";
    public const string UnknownFunction = "UNKNOWN_FUNCTION";
    public const string UnknownError = "UNKNOWN_ERROR";
    public const string Cancelled = "CANCELLED";
    public const string Timeout = "TIMEOUT";
    public const string Disposed = "DISPOSED";
    public const string NoListener = "NO_LISTENER";
    public const string Duplicate = "DUPLICATE";
    public const string TooManyPending = "TOO_MANY_PENDING";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        InvalidFunctionCall,
        InvalidArguments,
        ExecutionError,
        ExecutionFailed,
        UnknownFunction,
        UnknownError,
        Cancelled,
        Timeout,
        Disposed,
        NoListener,
        Duplicate,
        TooManyPending,
    };
}

/// <summary>Error thrown when an RPC function execution fails.</summary>
public class A2uiRpcError : A2uiError
{
    public A2uiRpcError(
        string message,
        string code = RpcErrorCodes.UnknownError,
        string? functionCallId = null,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        Exception? innerException = null)
        : base(ResolveMessage(message, code).Message, details, ResolveMessage(message, code).Code, null, null, functionCallId, innerException)
    {
    }

    private static (string Message, string Code) ResolveMessage(string message, string code)
    {
        var isFirstKnownCode = RpcErrorCodes.All.Contains(message);
        var isSecondLikeMessage = Regex.IsMatch(code, @"[\p{Ll}\s]") || string.IsNullOrEmpty(code);
        if (isFirstKnownCode && isSecondLikeMessage)
        {
            return (code, message);
        }

        return (message, code);
    }
}

/// <summary>Exception raised when compiling/parsing an A2UI format block fails.</summary>
public class A2uiCompilationError : A2uiError, IA2uiCompilationError
{
    public string RawContent { get; }
    public int? Line { get; }
    public int? Column { get; }
    public string? HelpMessage { get; }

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

/// <summary>Raised when a readable format block says something the catalog refuses.</summary>
public sealed class A2uiCompilationValidationError : A2uiValidationError, IA2uiCompilationError
{
    public string RawContent { get; }
    public int? Line { get; }
    public int? Column { get; }
    public string? HelpMessage { get; }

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

