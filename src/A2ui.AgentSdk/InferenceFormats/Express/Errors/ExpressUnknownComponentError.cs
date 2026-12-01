
namespace A2ui.AgentSdk.InferenceFormats.Express;

public sealed class ExpressUnknownComponentError : ExpressValidationError
{
    public string ComponentName { get; }
    public IReadOnlyList<string> AvailableComponents { get; }

    public ExpressUnknownComponentError(string componentName, IEnumerable<string> availableComponents)
        : base($"Unknown component '{componentName}'. Available components: {string.Join(", ", availableComponents)}")
    {
        ComponentName = componentName;
        AvailableComponents = availableComponents.ToList();
    }
}
