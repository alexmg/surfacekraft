
namespace A2ui.AgentSdk.InferenceFormats.Express;

public abstract class ExpressError : Exception
{
    protected ExpressError(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
