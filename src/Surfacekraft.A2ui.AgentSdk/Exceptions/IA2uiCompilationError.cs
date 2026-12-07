
namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>Interface for compilation errors thrown by A2UI format compilers.</summary>
public interface IA2uiCompilationError
{
    /// <summary>Gets the raw block content that failed compilation.</summary>
    string RawContent { get; }

    /// <summary>Gets the 1-based source line number where compilation failed, if known.</summary>
    int? Line { get; }

    /// <summary>Gets the 1-based source column number where compilation failed, if known.</summary>
    int? Column { get; }

    /// <summary>Gets optional remediation guidance for correcting the block.</summary>
    string? HelpMessage { get; }
}
