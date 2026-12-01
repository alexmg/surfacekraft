namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Opens the specified URL in a browser or handler (v1.0).</summary>
public sealed class OpenUrl : FunctionCall
{
    public OpenUrl(DynamicString url, string? catalogId = null)
        : base("openUrl", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["url"] = url }, catalogId)
    {
    }
}
