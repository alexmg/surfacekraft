namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Opens the specified URL in a browser or handler.</summary>
public sealed class OpenUrl : FunctionCall
{
    /// <summary>Initializes a new <see cref="OpenUrl"/> function call.</summary>
    /// <param name="url">The URI to open.</param>
    /// <param name="returnType">Optional expected return type override.</param>
    public OpenUrl(string url, string? returnType = null)
        : base("openUrl", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["url"] = url }, returnType)
    {
    }
}
