
namespace A2ui.AgentSdk.InferenceFormats.Express;

public sealed class ExpressDuplicatePropertyError : ExpressValidationError
{
    public string ComponentName { get; }
    public string PropertyName { get; }

    public ExpressDuplicatePropertyError(string componentName, string propertyName)
        : base($"Component '{componentName}' specifies property '{propertyName}' more than once.")
    {
        ComponentName = componentName;
        PropertyName = propertyName;
    }
}
