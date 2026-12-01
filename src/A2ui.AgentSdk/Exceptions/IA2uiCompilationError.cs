
namespace A2ui.AgentSdk.Exceptions;

/// <summary>Interface for compilation errors thrown by A2UI format compilers.</summary>
public interface IA2uiCompilationError
{
    string RawContent { get; }
    int? Line { get; }
    int? Column { get; }
    string? HelpMessage { get; }
}
