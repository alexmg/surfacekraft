namespace A2ui.AgentSdk.Builder.V09;

/// <summary>Checks that the value is not null, undefined, or empty.</summary>
public sealed class Required : FunctionCall
{
    public Required(DynamicValue value, string? returnType = null)
        : base("required", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, returnType)
    {
    }
}

/// <summary>Checks that the value matches a regular expression string.</summary>
public sealed class Regex : FunctionCall
{
    public Regex(DynamicString value, string pattern, string? returnType = null)
        : base(
            "regex",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["value"] = value,
                ["pattern"] = pattern,
            },
            returnType)
    {
    }
}

/// <summary>Checks string length constraints.</summary>
public sealed class Length : FunctionCall
{
    public Length(DynamicString value, double? min = null, double? max = null, string? returnType = null)
        : base("length", BuildArgs(value, min, max), returnType)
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

/// <summary>Checks numeric range constraints.</summary>
public sealed class Numeric : FunctionCall
{
    public Numeric(DynamicNumber value, double? min = null, double? max = null, string? returnType = null)
        : base("numeric", BuildArgs(value, min, max), returnType)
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

/// <summary>Checks that the value is a valid email address.</summary>
public sealed class Email : FunctionCall
{
    public Email(DynamicString value, string? returnType = null)
        : base("email", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, returnType)
    {
    }
}

/// <summary>Performs string interpolation of data model values and catalog functions.</summary>
public sealed class FormatString : FunctionCall
{
    public FormatString(DynamicString value, string? returnType = null)
        : base("formatString", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, returnType)
    {
    }
}

/// <summary>Formats a number with optional grouping and decimal precision.</summary>
public sealed class FormatNumber : FunctionCall
{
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

/// <summary>Formats a number as a currency string.</summary>
public sealed class FormatCurrency : FunctionCall
{
    public FormatCurrency(
        DynamicNumber value,
        DynamicString currency,
        DynamicNumber? decimals = null,
        DynamicBoolean? grouping = null,
        string? returnType = null)
        : base("formatCurrency", BuildArgs(value, currency, decimals, grouping), returnType)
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

/// <summary>Formats a timestamp into a string using a pattern.</summary>
public sealed class FormatDate : FunctionCall
{
    public FormatDate(DynamicValue value, DynamicString format, string? returnType = null)
        : base(
            "formatDate",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["value"] = value,
                ["format"] = format,
            },
            returnType)
    {
    }
}

/// <summary>Returns a localized pluralized string based on CLDR plural categories.</summary>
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

/// <summary>Opens the specified URL in a browser or handler.</summary>
public sealed class OpenUrl : FunctionCall
{
    public OpenUrl(string url, string? returnType = null)
        : base("openUrl", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["url"] = url }, returnType)
    {
    }
}

/// <summary>Performs a logical AND operation on a list of boolean values.</summary>
public sealed class And : FunctionCall
{
    public And(IEnumerable<DynamicBoolean> values, string? returnType = null)
        : base(
            "and",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["values"] = DynamicValue.FromArray(values.Select(v => (DynamicValue)v)),
            },
            returnType)
    {
    }
}

/// <summary>Performs a logical OR operation on a list of boolean values.</summary>
public sealed class Or : FunctionCall
{
    public Or(IEnumerable<DynamicBoolean> values, string? returnType = null)
        : base(
            "or",
            new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
            {
                ["values"] = DynamicValue.FromArray(values.Select(v => (DynamicValue)v)),
            },
            returnType)
    {
    }
}

/// <summary>Performs a logical NOT operation on a boolean value.</summary>
public sealed class Not : FunctionCall
{
    public Not(DynamicBoolean value, string? returnType = null)
        : base("not", new Dictionary<string, DynamicValue>(StringComparer.Ordinal) { ["value"] = value }, returnType)
    {
    }
}
