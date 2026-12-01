namespace A2ui.AgentSdk.Builder.V09;

/// <summary>Opens the specified URL in a browser or handler.</summary>
public sealed class OpenUrl : FunctionCall
{
    public OpenUrl(string url, string? returnType = null)
        : base("openUrl", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["url"] = url }, returnType)
    {
    }
}
