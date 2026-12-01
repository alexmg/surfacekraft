
namespace A2ui.AgentSdk.InferenceFormats.Express;

public sealed record CallNode(
    string Name,
    List<object?> Args,
    Dictionary<string, object?> Kwargs) : ExpressNode;
