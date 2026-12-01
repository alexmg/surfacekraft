namespace A2ui.AgentSdk.Builder.V10;

/// <summary>Returns a localized pluralized string based on CLDR plural categories (v1.0).</summary>
public sealed class Pluralize : FunctionCall
{
    public Pluralize(
        DynamicNumber value,
        DynamicString other,
        DynamicString? zero = null,
        DynamicString? one = null,
        DynamicString? two = null,
        DynamicString? few = null,
        DynamicString? many = null,
        string? catalogId = null)
        : base("pluralize", BuildArgs(value, other, zero, one, two, few, many), catalogId)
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
