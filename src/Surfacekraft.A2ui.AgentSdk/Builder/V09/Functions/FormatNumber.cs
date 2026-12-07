namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Formats a number with optional grouping and decimal precision.</summary>
public sealed class FormatNumber : FunctionCall
{
    /// <summary>Initializes a new <see cref="FormatNumber"/> function call.</summary>
    /// <param name="value">The numeric value to format.</param>
    /// <param name="decimals">Optional number of decimal places to display.</param>
    /// <param name="grouping">Optional flag controlling locale-specific grouping separators; defaults to <see langword="true"/>.</param>
    /// <param name="returnType">Optional expected return type override.</param>
    public FormatNumber(
        DynamicNumber value,
        DynamicNumber? decimals = null,
        DynamicBoolean? grouping = null,
        string? returnType = null)
        : base("formatNumber", BuildArgs(value, decimals, grouping), returnType)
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
