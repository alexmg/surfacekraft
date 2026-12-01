namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Formats a number as a currency string (v1.0).</summary>
public sealed class FormatCurrency : FunctionCall
{
    public FormatCurrency(
        DynamicNumber value,
        DynamicString currency,
        DynamicNumber? decimals = null,
        DynamicBoolean? grouping = null,
        string? catalogId = null)
        : base("formatCurrency", BuildArgs(value, currency, decimals, grouping), catalogId)
    {
    }

    private static Dictionary<string, DynamicValue> BuildArgs(
        DynamicNumber value,
        DynamicString currency,
        DynamicNumber? decimals,
        DynamicBoolean? grouping)
    {
        var args = new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
        {
            ["value"] = value,
            ["currency"] = currency,
        };
        if (decimals is not null) args["decimals"] = decimals;
        if (grouping is not null) args["grouping"] = grouping;
        return args;
    }
}
