
namespace A2ui.AgentSdk.InferenceFormats.Express;

public sealed class ExpressUndefinedRootError : ExpressValidationError
{
    public string RootId { get; }

    public ExpressUndefinedRootError(string rootId = "root")
        : base($"Surface does not define a '{rootId}' component.")
    {
        RootId = rootId;
    }
}
