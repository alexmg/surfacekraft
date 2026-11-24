namespace A2UI.AgentSdk.Builder.V10;

/// <summary>Checks that the value is not null, undefined, or empty (v1.0).</summary>
public sealed class Required : FunctionCall
{
    public Required(DynamicValue value, string? catalogId = null)
        : base("required", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, catalogId)
    {
    }
}

/// <summary>Checks that the value matches a regular expression string (v1.0).</summary>
public sealed class Regex : FunctionCall
{
    public Regex(DynamicString value, string pattern, string? catalogId = null)
        : base(
            "regex",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["value"] = value,
                ["pattern"] = pattern,
            },
            catalogId)
    {
    }
}

/// <summary>Checks string length constraints (v1.0).</summary>
public sealed class Length : FunctionCall
{
    public Length(DynamicString value, double? min = null, double? max = null, string? catalogId = null)
        : base("length", BuildArgs(value, min, max), catalogId)
    {
    }

    private static Dictionary<string, DynamicValue> BuildArgs(DynamicString value, double? min, double? max)
    {
        var args = new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value };
        if (min.HasValue) args["min"] = min.Value;
        if (max.HasValue) args["max"] = max.Value;
        return args;
    }
}

/// <summary>Checks numeric range constraints (v1.0).</summary>
public sealed class Numeric : FunctionCall
{
    public Numeric(DynamicNumber value, double? min = null, double? max = null, string? catalogId = null)
        : base("numeric", BuildArgs(value, min, max), catalogId)
    {
    }

    private static Dictionary<string, DynamicValue> BuildArgs(DynamicNumber value, double? min, double? max)
    {
        var args = new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value };
        if (min.HasValue) args["min"] = min.Value;
        if (max.HasValue) args["max"] = max.Value;
        return args;
    }
}

/// <summary>Checks that the value is a valid email address (v1.0).</summary>
public sealed class Email : FunctionCall
{
    public Email(DynamicString value, string? catalogId = null)
        : base("email", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, catalogId)
    {
    }
}

/// <summary>Performs string interpolation of data model values and catalog functions (v1.0).</summary>
public sealed class FormatString : FunctionCall
{
    public FormatString(DynamicString value, string? catalogId = null)
        : base("formatString", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, catalogId)
    {
    }
}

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

/// <summary>Formats a timestamp into a string using a pattern (v1.0).</summary>
public sealed class FormatDate : FunctionCall
{
    public FormatDate(DynamicValue value, DynamicString format, string? catalogId = null)
        : base(
            "formatDate",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["value"] = value,
                ["format"] = format,
            },
            catalogId)
    {
    }
}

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

/// <summary>Opens the specified URL in a browser or handler (v1.0).</summary>
public sealed class OpenUrl : FunctionCall
{
    public OpenUrl(DynamicString url, string? catalogId = null)
        : base("openUrl", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["url"] = url }, catalogId)
    {
    }
}

/// <summary>Performs a logical AND operation on a list of boolean values (v1.0).</summary>
public sealed class And : FunctionCall
{
    public And(IEnumerable<DynamicBoolean> values, string? catalogId = null)
        : base(
            "and",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["values"] = DynamicValue.FromArray(values.Select(v => (DynamicValue)v)),
            },
            catalogId)
    {
    }
}

/// <summary>Performs a logical OR operation on a list of boolean values (v1.0).</summary>
public sealed class Or : FunctionCall
{
    public Or(IEnumerable<DynamicBoolean> values, string? catalogId = null)
        : base(
            "or",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["values"] = DynamicValue.FromArray(values.Select(v => (DynamicValue)v)),
            },
            catalogId)
    {
    }
}

/// <summary>Performs a logical NOT operation on a boolean value (v1.0).</summary>
public sealed class Not : FunctionCall
{
    public Not(DynamicBoolean value, string? catalogId = null)
        : base("not", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, catalogId)
    {
    }
}
