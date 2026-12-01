
namespace A2ui.AgentSdk.Exceptions;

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
