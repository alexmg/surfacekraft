
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Validation error raised when a component call specifies a property not defined by its catalog schema.
/// </summary>
public sealed class ExpressUnknownPropertyError : ExpressValidationError
{
    /// <summary>
    /// Gets the component name.
    /// </summary>
    public string ComponentName { get; }

    /// <summary>
    /// Gets the unrecognized property name.
    /// </summary>
    public string PropertyName { get; }

    /// <summary>
    /// Gets the list of valid property names defined for the component.
    /// </summary>
    public IReadOnlyList<string> ValidProperties { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressUnknownPropertyError"/> class.
    /// </summary>
    /// <param name="componentName">The component name.</param>
    /// <param name="propertyName">The unrecognized property name.</param>
    /// <param name="validProperties">The valid property names for the component.</param>
    public ExpressUnknownPropertyError(string componentName, string propertyName, IEnumerable<string> validProperties)
        : base($"Component '{componentName}' does not have property '{propertyName}'. Valid properties: {string.Join(", ", validProperties)}")
    {
        ComponentName = componentName;
        PropertyName = propertyName;
        ValidProperties = validProperties.ToList();
    }
}
