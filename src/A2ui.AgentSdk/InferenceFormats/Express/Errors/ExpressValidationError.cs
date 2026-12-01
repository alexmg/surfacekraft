
namespace A2ui.AgentSdk.InferenceFormats.Express;

public class ExpressValidationError : ExpressError
{
    public ExpressValidationError(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
