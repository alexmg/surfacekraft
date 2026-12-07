namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Opens the specified URL in a browser or handler (v1.0).</summary>
public sealed class OpenUrl : FunctionCall
{
    /// <summary>Initializes a new <see cref="OpenUrl"/> function call (<c>@call: "openUrl"</c>).</summary>
    /// <param name="url">The URL to open in a browser or handler (requires user activation).</param>
    /// <param name="catalogId">Optional catalog ID overriding the surface-level default catalog.</param>
    public OpenUrl(DynamicString url, string? catalogId = null)
        : base("openUrl", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["url"] = url }, catalogId)
    {
    }
}
