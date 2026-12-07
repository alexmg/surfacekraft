
namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>RPC error codes matching A2UI protocol specification.</summary>
public static class RpcErrorCodes
{
    /// <summary>The function call structure or payload is invalid.</summary>
    public const string InvalidFunctionCall = "INVALID_FUNCTION_CALL";

    /// <summary>One or more function arguments failed validation.</summary>
    public const string InvalidArguments = "INVALID_ARGUMENTS";

    /// <summary>An unexpected error occurred during RPC execution.</summary>
    public const string ExecutionError = "EXECUTION_ERROR";

    /// <summary>The invoked RPC function reported an execution failure.</summary>
    public const string ExecutionFailed = "EXECUTION_FAILED";

    /// <summary>The requested RPC function name is not registered.</summary>
    public const string UnknownFunction = "UNKNOWN_FUNCTION";

    /// <summary>An unclassified RPC error occurred.</summary>
    public const string UnknownError = "UNKNOWN_ERROR";

    /// <summary>The RPC call was cancelled before completion.</summary>
    public const string Cancelled = "CANCELLED";

    /// <summary>The RPC call exceeded its configured timeout.</summary>
    public const string Timeout = "TIMEOUT";

    /// <summary>The RPC client or channel was disposed while the call was pending.</summary>
    public const string Disposed = "DISPOSED";

    /// <summary>No response listener was available to receive the RPC response.</summary>
    public const string NoListener = "NO_LISTENER";

    /// <summary>A pending RPC call with the same call identifier already exists.</summary>
    public const string Duplicate = "DUPLICATE";

    /// <summary>The maximum number of concurrent pending RPC calls was exceeded.</summary>
    public const string TooManyPending = "TOO_MANY_PENDING";

    /// <summary>Set containing all known A2UI RPC error code strings.</summary>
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
