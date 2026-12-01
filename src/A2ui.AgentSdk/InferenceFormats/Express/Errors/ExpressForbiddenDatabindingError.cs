
namespace A2ui.AgentSdk.InferenceFormats.Express;

public sealed class ExpressForbiddenDatabindingError : ExpressValidationError
{
    public string ComponentName { get; }
    public string PropertyName { get; }

    public ExpressForbiddenDatabindingError(string componentName, string propertyName)
        : base($"Property '{propertyName}' of component '{componentName}' does not support dynamic data binding ($path).")
    {
        ComponentName = componentName;
        PropertyName = propertyName;
    }
}
