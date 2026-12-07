namespace Surfacekraft.A2ui.AgentSdk.Builder.V09;

/// <summary>Returns a localized pluralized string based on CLDR plural categories.</summary>
public sealed class Pluralize : FunctionCall
{
    /// <summary>Initializes a new <see cref="Pluralize"/> function call.</summary>
    /// <param name="value">The numeric count used to determine the CLDR plural category.</param>
    /// <param name="other">The default/fallback string used for general plural cases.</param>
    /// <param name="zero">Optional string for the <c>zero</c> plural category.</param>
    /// <param name="one">Optional string for the <c>one</c> plural category.</param>
    /// <param name="two">Optional string for the <c>two</c> plural category.</param>
    /// <param name="few">Optional string for the <c>few</c> plural category.</param>
    /// <param name="many">Optional string for the <c>many</c> plural category.</param>
    /// <param name="returnType">Optional expected return type override.</param>
    public Pluralize(
        DynamicNumber value,
        DynamicString other,
        DynamicString? zero = null,
        DynamicString? one = null,
        DynamicString? two = null,
        DynamicString? few = null,
        DynamicString? many = null,
        string? returnType = null)
        : base("pluralize", BuildArgs(value, other, zero, one, two, few, many), returnType)
    {
    }

    private static Dictionary<string, DynamicValue> BuildArgs(
        DynamicNumber value,
        DynamicString other,
        DynamicString? zero,
        DynamicString? one,
        DynamicString? two,
        DynamicString? few,
        DynamicString? many)
    {
        var args = new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
        {
            ["value"] = value,
            ["other"] = other,
        };
        if (zero is not null) args["zero"] = zero;
        if (one is not null) args["one"] = one;
        if (two is not null) args["two"] = two;
        if (few is not null) args["few"] = few;
        if (many is not null) args["many"] = many;
        return args;
    }
}
