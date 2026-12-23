namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Configuration options for <see cref="JevPresentationRouter"/> (TypeSafe System One API).
/// </summary>
public sealed class JevPresentationRouterOptions
{
    /// <summary>Default TypeSafe System One API endpoint.</summary>
    public const string DefaultEndpoint = "https://api.typesafe.ai/v1/systemone";

    /// <summary>Default Jev classifier model alias.</summary>
    public const string DefaultModel = "jev-latest";

    /// <summary>Gets or sets the System One API endpoint URL.</summary>
    public Uri Endpoint { get; set; } = new(DefaultEndpoint);

    /// <summary>
    /// Gets or sets the bearer API key. When unset, <see cref="JevPresentationRouter"/> reads
    /// the <c>TYPESAFE_API_KEY</c> environment variable.
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>Gets or sets the Jev model identifier (defaults to <c>"jev-latest"</c>).</summary>
    public string Model { get; set; } = DefaultModel;

    /// <summary>Gets or sets the per-request HTTP timeout (defaults to 15 seconds).</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(15);
}
