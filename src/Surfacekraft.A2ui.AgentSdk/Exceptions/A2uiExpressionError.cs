
namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>Error thrown when parsing or evaluating expressions and functions.</summary>
public class A2uiExpressionError : A2uiError
{
    /// <inheritdoc />
    public override string? DefaultCode => "EXPRESSION_ERROR";

    /// <summary>Gets the failing expression text, if available.</summary>
    public string? Expression { get; }

    /// <summary>Initializes a new <see cref="A2uiExpressionError"/>.</summary>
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
