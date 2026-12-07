
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Validation error raised when a surface-creating scope does not define a <c>root</c> component.
/// </summary>
public sealed class ExpressUndefinedRootError : ExpressValidationError
{
    /// <summary>
    /// Gets the expected root component ID.
    /// </summary>
    public string RootId { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressUndefinedRootError"/> class.
    /// </summary>
    /// <param name="rootId">The expected root component ID (defaults to <c>"root"</c>).</param>
    public ExpressUndefinedRootError(string rootId = "root")
        : base($"Surface does not define a '{rootId}' component.")
    {
        RootId = rootId;
    }
}
