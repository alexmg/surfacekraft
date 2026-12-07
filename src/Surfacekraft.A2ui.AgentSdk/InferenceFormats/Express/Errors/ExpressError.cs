
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Base exception class for A2UI Express parsing and validation errors.
/// </summary>
public abstract class ExpressError : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressError"/> class with a specified error message
    /// and an optional reference to the inner exception that is the cause of this exception.
    /// </summary>
    /// <param name="message">The error message that explains the reason for the exception.</param>
    /// <param name="innerException">The exception that is the cause of the current exception, or <see langword="null"/>.</param>
    protected ExpressError(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
