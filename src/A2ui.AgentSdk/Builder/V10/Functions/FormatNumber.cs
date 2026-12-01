namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Formats a number with optional grouping and decimal precision (v1.0).</summary>
public sealed class FormatNumber : FunctionCall
{
    public FormatNumber(
        DynamicNumber value,
        DynamicNumber? decimals = null,
        DynamicBoolean? grouping = null,
        string? catalogId = null)
        : base("formatNumber", BuildArgs(value, decimals, grouping), catalogId)
    {
    }

    private static Dictionary<string, DynamicValue> BuildArgs(
        DynamicNumber value,
        DynamicNumber? decimals,
        DynamicBoolean? grouping)
    {
        var args = new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value };
        if (decimals is not null) args["decimals"] = decimals;
        if (grouping is not null) args["grouping"] = grouping;
        return args;
    }
}
