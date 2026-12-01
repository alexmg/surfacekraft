
namespace A2ui.AgentSdk.InferenceFormats.Express;

public sealed record AssignmentStatement(
    string Target,
    bool IsPathTarget,
    object? Value) : StatementNode;
