namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Immutable configuration for A2UI payload and component validation.
/// </summary>
public sealed class ValidationConfig
{
    /// <summary>Gets the expected root component identifier (defaults to <c>"root"</c>).</summary>
    public string RootId { get; }

    /// <summary>Gets a value indicating whether components unreachable from the root are permitted.</summary>
    public bool AllowOrphanComponents { get; }

    /// <summary>Gets a value indicating whether references to missing component IDs are permitted.</summary>
    public bool AllowDanglingReferences { get; }

    /// <summary>Gets a value indicating whether payloads lacking a root component are permitted.</summary>
    public bool AllowMissingRoot { get; }

    /// <summary>Gets a value indicating whether unrecognized components, functions, or extra properties are permitted.</summary>
    public bool AllowUnknownElements { get; }

    /// <summary>Gets the optional list of permitted message type names.</summary>
    public IReadOnlyList<string>? AllowedMessages { get; }

    /// <summary>Gets the optional maximum component tree depth.</summary>
    public int? MaxDepth { get; }

    /// <summary>
    /// Whether to enforce strict integrity (all components must be valid, all refs resolved).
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
    /// Gets a strict validation configuration enforcing full integrity, topology, and depth checks.
    /// </summary>
    public static ValidationConfig Strict { get; } = new(
        rootId: "root",
        allowOrphanComponents: false,
        allowDanglingReferences: false,
        allowMissingRoot: false,
        allowUnknownElements: false,
        strictIntegrity: true,
        validateTopology: true,
        validateRecursionAndPaths: true);

    /// <summary>
    /// Gets a relaxed validation configuration suitable for progressive/streaming payloads.
    /// </summary>
    public static ValidationConfig Relaxed { get; } = new(
        rootId: "root",
        allowOrphanComponents: true,
        allowDanglingReferences: true,
        allowMissingRoot: true,
        allowUnknownElements: true,
        strictIntegrity: false,
        validateTopology: true,
        validateRecursionAndPaths: true);

    /// <summary>
    /// Initializes a new <see cref="ValidationConfig"/> instance.
    /// </summary>
    public ValidationConfig(
        string rootId = "root",
        bool allowOrphanComponents = false,
        bool allowDanglingReferences = false,
        bool allowMissingRoot = false,
        bool allowUnknownElements = false,
        IReadOnlyList<string>? allowedMessages = null,
        int? maxDepth = null,
        bool? strictIntegrity = null,
        bool validateTopology = true,
        bool validateRecursionAndPaths = true)
    {
        RootId = string.IsNullOrEmpty(rootId) ? "root" : rootId;
        AllowOrphanComponents = allowOrphanComponents;
        AllowDanglingReferences = allowDanglingReferences;
        AllowMissingRoot = allowMissingRoot;
        AllowUnknownElements = allowUnknownElements;
        AllowedMessages = allowedMessages;
        MaxDepth = maxDepth;
        StrictIntegrity = strictIntegrity ?? (!allowOrphanComponents && !allowDanglingReferences && !allowMissingRoot);
        ValidateTopology = validateTopology;
        ValidateRecursionAndPaths = validateRecursionAndPaths;
    }
}
