
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Validation error raised when a catalog function call passes an unknown parameter name.
/// </summary>
public sealed class ExpressInvalidParamError : ExpressValidationError
{
    /// <summary>
    /// Gets the function name.
    /// </summary>
    public string FunctionName { get; }

    /// <summary>
    /// Gets the unrecognized parameter name.
    /// </summary>
    public string ParamName { get; }

    /// <summary>
    /// Gets the list of valid parameter names accepted by the function.
    /// </summary>
    public IReadOnlyList<string> ValidParams { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressInvalidParamError"/> class.
    /// </summary>
    /// <param name="functionName">The function name.</param>
    /// <param name="paramName">The invalid parameter name.</param>
    /// <param name="validParams">The valid parameter names defined for the function.</param>
    public ExpressInvalidParamError(string functionName, string paramName, IEnumerable<string> validParams)
        : base($"Function '{functionName}' does not accept parameter '{paramName}'. Valid parameters: {string.Join(", ", validParams)}")
    {
        FunctionName = functionName;
        ParamName = paramName;
        ValidParams = validParams.ToList();
    }
}
