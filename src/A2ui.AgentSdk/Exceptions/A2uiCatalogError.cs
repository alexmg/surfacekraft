
namespace A2ui.AgentSdk.Exceptions;

/// <summary>Error thrown when a catalog configuration or loading error occurs.</summary>
public class A2uiCatalogError : A2uiError
{
    public override string? DefaultCode => "CATALOG_NOT_FOUND";
    public string? CatalogId { get; }

    public A2uiCatalogError(
        string message,
        string? catalogId = null,
        IReadOnlyList<A2uiErrorDetail>? details = null,
        string? code = null,
        string? path = null,
        string? surfaceId = null,
        string? functionCallId = null,
        Exception? innerException = null)
        : base(message, details, code, path, surfaceId, functionCallId, innerException)
    {
        CatalogId = catalogId;
    }
}
