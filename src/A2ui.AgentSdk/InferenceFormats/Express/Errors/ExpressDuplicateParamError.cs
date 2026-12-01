
namespace A2ui.AgentSdk.InferenceFormats.Express;

public sealed class ExpressDuplicateParamError : ExpressValidationError
{
    public string FunctionName { get; }
    public string ParamName { get; }

    public ExpressDuplicateParamError(string functionName, string paramName)
        : base($"Function '{functionName}' specifies parameter '{paramName}' more than once.")
    {
        FunctionName = functionName;
        ParamName = paramName;
    }
}
