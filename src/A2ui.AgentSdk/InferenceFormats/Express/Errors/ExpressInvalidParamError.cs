
namespace A2ui.AgentSdk.InferenceFormats.Express;

public sealed class ExpressInvalidParamError : ExpressValidationError
{
    public string FunctionName { get; }
    public string ParamName { get; }
    public IReadOnlyList<string> ValidParams { get; }

    public ExpressInvalidParamError(string functionName, string paramName, IEnumerable<string> validParams)
        : base($"Function '{functionName}' does not accept parameter '{paramName}'. Valid parameters: {string.Join(", ", validParams)}")
    {
        FunctionName = functionName;
        ParamName = paramName;
        ValidParams = validParams.ToList();
    }
}
