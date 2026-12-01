
namespace A2ui.AgentSdk.InferenceFormats.Express;

public sealed class ExpressUnknownPropertyError : ExpressValidationError
{
    public string ComponentName { get; }
    public string PropertyName { get; }
    public IReadOnlyList<string> ValidProperties { get; }

    public ExpressUnknownPropertyError(string componentName, string propertyName, IEnumerable<string> validProperties)
        : base($"Component '{componentName}' does not have property '{propertyName}'. Valid properties: {string.Join(", ", validProperties)}")
    {
        ComponentName = componentName;
        PropertyName = propertyName;
        ValidProperties = validProperties.ToList();
    }
}
