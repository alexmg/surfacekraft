namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Deny-by-default authorization policy for server-mediated Open Intelligent UI host functions
/// (<c>Websandbox.connection.remote.*</c>).
/// </summary>
public sealed class IntelligentUiHostFunctionPolicy
{
    /// <summary>Gets or sets whether non-read-only functions require explicit user confirmation. Defaults to <see langword="true"/>.</summary>
    public bool RequireConfirmationForNonReadOnly { get; set; } = true;

    /// <summary>Gets or sets whether destructive functions require explicit user confirmation. Defaults to <see langword="true"/>.</summary>
    public bool RequireConfirmationForDestructive { get; set; } = true;

    /// <summary>Gets the set of function names unconditionally denied even if registered.</summary>
    public ISet<string> DeniedFunctions { get; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Gets the set of function names that always require user confirmation.</summary>
    public ISet<string> ConfirmationRequiredFunctions { get; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Gets or sets the lifetime of single-use confirmation challenge tokens. Defaults to 2 minutes.</summary>
    public TimeSpan ConfirmationTokenTtl { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Gets or sets the maximum number of unconsumed confirmation challenges retained; the oldest are evicted first.
    /// Defaults to 512. Read when <see cref="IntelligentUiHostFunctionRegistry"/> is constructed.
    /// </summary>
    public int MaxPendingChallenges { get; set; } = 512;

    /// <summary>
    /// When <see langword="true"/>, <c>POST /invoke</c> rejects requests without a session key (for example, anonymous callers)
    /// with <c>401</c>. Defaults to <see langword="false"/> for local development; enable it on any host exposed beyond localhost.
    /// </summary>
    public bool RequireSession { get; set; }

    /// <summary>Gets or sets the maximum accepted JSON body size in bytes for invocation requests. Defaults to 64 KiB.</summary>
    public int MaxRequestBodyBytes { get; set; } = 64 * 1024;

    /// <summary>Evaluates whether <paramref name="function"/> may execute immediately, requires confirmation, or is denied.</summary>
    public IntelligentUiHostFunctionDecision Evaluate(IntelligentUiHostFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);

        if (DeniedFunctions.Contains(function.Name))
        {
            return IntelligentUiHostFunctionDecision.Deny($"Host function '{function.Name}' is denied by policy.");
        }

        if (ConfirmationRequiredFunctions.Contains(function.Name))
        {
            return IntelligentUiHostFunctionDecision.RequireConfirmation(
                $"Host function '{function.Name}' requires explicit user confirmation.");
        }

        if (function.DestructiveHint && RequireConfirmationForDestructive)
        {
            return IntelligentUiHostFunctionDecision.RequireConfirmation(
                $"Host function '{function.Name}' is marked destructive and requires explicit user confirmation.");
        }

        if (!function.ReadOnlyHint && RequireConfirmationForNonReadOnly)
        {
            return IntelligentUiHostFunctionDecision.RequireConfirmation(
                $"Host function '{function.Name}' may modify state and requires explicit user confirmation.");
        }

        return IntelligentUiHostFunctionDecision.Allow;
    }
}
