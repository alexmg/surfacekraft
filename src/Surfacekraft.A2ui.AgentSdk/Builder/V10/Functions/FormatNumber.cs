namespace Surfacekraft.A2ui.AgentSdk.Builder.V10;

/// <summary>Formats a number with optional grouping and decimal precision (v1.0).</summary>
public sealed class FormatNumber : FunctionCall
{
    /// <summary>Initializes a new <see cref="FormatNumber"/> function call (<c>@call: "formatNumber"</c>).</summary>
    /// <param name="value">The number to format.</param>
    /// <param name="decimals">Optional number of decimal places to display.</param>
    /// <param name="grouping">Optional flag controlling locale-specific grouping separators.</param>
    /// <param name="catalogId">Optional catalog ID overriding the surface-level default catalog.</param>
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
