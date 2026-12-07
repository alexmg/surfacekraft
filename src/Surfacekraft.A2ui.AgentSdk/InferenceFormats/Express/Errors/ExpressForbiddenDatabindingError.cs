
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Validation error raised when a dynamic data-binding path (<c>$path</c>) is used on a component property that does not allow data binding.
/// </summary>
public sealed class ExpressForbiddenDatabindingError : ExpressValidationError
{
    /// <summary>
    /// Gets the component name.
    /// </summary>
    public string ComponentName { get; }

    /// <summary>
    /// Gets the property name that forbids data binding.
    /// </summary>
    public string PropertyName { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressForbiddenDatabindingError"/> class.
    /// </summary>
    /// <param name="componentName">The component name.</param>
    /// <param name="propertyName">The property name that does not support data binding.</param>
    public ExpressForbiddenDatabindingError(string componentName, string propertyName)
        : base($"Property '{propertyName}' of component '{componentName}' does not support dynamic data binding ($path).")
    {
        ComponentName = componentName;
        PropertyName = propertyName;
    }
}
