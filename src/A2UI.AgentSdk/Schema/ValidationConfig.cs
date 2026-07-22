using System.Text.Json.Nodes;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Exceptions;

namespace A2UI.AgentSdk.Schema;

/// <summary>
/// Immutable configuration for payload validation. Follows standard .NET options pattern.
/// </summary>
public sealed class ValidationConfig
{
    /// <summary>
    /// Whether to enforce strict integrity (all components must be valid, all refs resolved).
    /// When false, unknown component types are allowed and unreachable nodes are ignored.
    /// </summary>
    public bool StrictIntegrity { get; }

    /// <summary>
    /// Whether to validate component topology (reachable from root, no orphans).
    /// </summary>
    public bool ValidateTopology { get; }

    /// <summary>
    /// Whether to validate recursion depth and path constraints.
    /// </summary>
    public bool ValidateRecursionAndPaths { get; }

    /// <summary>
    /// Strict validation: all checks enabled. Use for production payloads.
    /// </summary>
    public static ValidationConfig Strict { get; } = new(strictIntegrity: true, validateTopology: true, validateRecursionAndPaths: true);

    /// <summary>
    /// Relaxed validation: skips integrity checks to allow placeholders (e.g., "loading_*" components).
    /// Use for incremental updates or when placeholder components are expected.
    /// </summary>
    public static ValidationConfig Relaxed { get; } = new(strictIntegrity: false, validateTopology: true, validateRecursionAndPaths: true);

    private ValidationConfig(bool strictIntegrity, bool validateTopology, bool validateRecursionAndPaths)
    {
        StrictIntegrity = strictIntegrity;
        ValidateTopology = validateTopology;
        ValidateRecursionAndPaths = validateRecursionAndPaths;
    }
}
