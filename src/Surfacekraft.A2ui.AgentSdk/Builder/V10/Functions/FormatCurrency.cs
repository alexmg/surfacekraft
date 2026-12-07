namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Formats a number as a currency string (v1.0).</summary>
public sealed class FormatCurrency : FunctionCall
{
    /// <summary>Initializes a new <see cref="FormatCurrency"/> function call (<c>@call: "formatCurrency"</c>).</summary>
    /// <param name="value">The monetary amount to format.</param>
    /// <param name="currency">The ISO 4217 currency code (for example, <c>"USD"</c> or <c>"EUR"</c>).</param>
    /// <param name="decimals">Optional number of decimal places to display.</param>
    /// <param name="grouping">Optional flag controlling locale-specific grouping separators.</param>
    /// <param name="catalogId">Optional catalog ID overriding the surface-level default catalog.</param>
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
