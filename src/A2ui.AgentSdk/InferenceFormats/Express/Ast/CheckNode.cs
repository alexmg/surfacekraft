
namespace A2ui.AgentSdk.InferenceFormats.Express;

public sealed record CheckNode(
    string Name,
    List<object?> Args) : ExpressNode;
