
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

internal sealed class PendingVariableException : Exception
{
    public string VariableName { get; }
    public PendingVariableException(string variableName)
        : base($"Pending variable '{variableName}'")
    {
        VariableName = variableName;
    }
}
