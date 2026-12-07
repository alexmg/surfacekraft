
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Validation error raised when a component call specifies the same property more than once.
/// </summary>
public sealed class ExpressDuplicatePropertyError : ExpressValidationError
{
    /// <summary>
    /// Gets the name of the component with the duplicate property.
    /// </summary>
    public string ComponentName { get; }

    /// <summary>
    /// Gets the name of the duplicated property.
    /// </summary>
    public string PropertyName { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressDuplicatePropertyError"/> class.
    /// </summary>
    /// <param name="componentName">The component name.</param>
    /// <param name="propertyName">The duplicated property name.</param>
    public ExpressDuplicatePropertyError(string componentName, string propertyName)
        : base($"Component '{componentName}' specifies property '{propertyName}' more than once.")
    {
        ComponentName = componentName;
        PropertyName = propertyName;
    }
}
