namespace A2UI.AgentSdk.Exceptions;

/// <summary>Base class for all A2UI-related errors.</summary>
public abstract class A2uiError : InvalidOperationException
{
    protected A2uiError(string message) : base(message) { }
}

/// <summary>Error thrown when A2UI JSON parsing fails.</summary>
public sealed class A2uiParseError : A2uiError
{
    public int? Line { get; }
    public int? Column { get; }

    public A2uiParseError(string message) : base(message) { }
    public A2uiParseError(string message, int? line = null, int? column = null) : base(message)
    {
        Line = line;
        Column = column;
    }
}

/// <summary>Error thrown when A2UI payload validation fails against a catalog schema.</summary>
public sealed class A2uiValidationError : A2uiError
{
    public A2uiValidationError(string message) : base(message) { }
}

/// <summary>Error thrown when a catalog configuration or loading error occurs.</summary>
public sealed class A2uiCatalogError : A2uiError
{
    public string? CatalogId { get; }

    public A2uiCatalogError(string message, string? catalogId = null) : base(message)
    {
        CatalogId = catalogId;
    }
}

/// <summary>Detail object for structured validation errors with line/column information.</summary>
public sealed class A2uiErrorDetail
{
    public string Message { get; }
    public int? Line { get; }
    public int? Column { get; }
    public string? Category { get; }

    public A2uiErrorDetail(string message, string? category = null, int? line = null, int? column = null)
    {
        Message = message;
        Category = category;
        Line = line;
        Column = column;
    }
}
