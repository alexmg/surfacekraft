using System.Text.RegularExpressions;

namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>Error thrown when an RPC function execution fails.</summary>
public class A2uiRpcError : A2uiError
{
    /// <summary>Initializes a new <see cref="A2uiRpcError"/>.</summary>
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
