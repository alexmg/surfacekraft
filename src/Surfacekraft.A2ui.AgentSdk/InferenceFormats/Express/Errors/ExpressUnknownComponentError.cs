
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Validation error raised when Express DSL code references a component type not present in the active catalog(s).
/// </summary>
public sealed class ExpressUnknownComponentError : ExpressValidationError
{
    /// <summary>
    /// Gets the unrecognized component name.
    /// </summary>
    public string ComponentName { get; }

    /// <summary>
    /// Gets the list of available component names in the catalog(s).
    /// </summary>
    public IReadOnlyList<string> AvailableComponents { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressUnknownComponentError"/> class.
    /// </summary>
    /// <param name="componentName">The unrecognized component name.</param>
    /// <param name="availableComponents">The component names available in the catalog(s).</param>
    public ExpressUnknownComponentError(string componentName, IEnumerable<string> availableComponents)
        : base($"Unknown component '{componentName}'. Available components: {string.Join(", ", availableComponents)}")
    {
        ComponentName = componentName;
        AvailableComponents = availableComponents.ToList();
    }
}
