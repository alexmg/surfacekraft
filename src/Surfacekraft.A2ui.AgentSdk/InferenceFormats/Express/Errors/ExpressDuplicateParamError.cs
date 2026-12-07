
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Validation error raised when a catalog function call specifies the same parameter more than once.
/// </summary>
public sealed class ExpressDuplicateParamError : ExpressValidationError
{
    /// <summary>
    /// Gets the name of the function with the duplicate parameter.
    /// </summary>
    public string FunctionName { get; }

    /// <summary>
    /// Gets the name of the duplicated parameter.
    /// </summary>
    public string ParamName { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressDuplicateParamError"/> class.
    /// </summary>
    /// <param name="functionName">The function name.</param>
    /// <param name="paramName">The duplicated parameter name.</param>
    public ExpressDuplicateParamError(string functionName, string paramName)
        : base($"Function '{functionName}' specifies parameter '{paramName}' more than once.")
    {
        FunctionName = functionName;
        ParamName = paramName;
    }
}
