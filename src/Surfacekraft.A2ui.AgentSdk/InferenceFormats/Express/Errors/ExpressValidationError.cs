
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Exception raised when syntactically valid Express DSL code violates semantic or schema constraints.
/// </summary>
public class ExpressValidationError : ExpressError
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressValidationError"/> class.
    /// </summary>
    /// <param name="message">The validation error description.</param>
    /// <param name="innerException">Optional inner exception that caused this error.</param>
    public ExpressValidationError(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
