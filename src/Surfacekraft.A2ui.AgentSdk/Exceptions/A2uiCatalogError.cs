
namespace Surfacekraft.A2ui.AgentSdk.Exceptions;

/// <summary>Error thrown when a catalog configuration or loading error occurs.</summary>
public class A2uiCatalogError : A2uiError
{
    /// <inheritdoc />
    public override string? DefaultCode => "CATALOG_NOT_FOUND";

    /// <summary>Gets the identifier of the missing or invalid catalog, if known.</summary>
    public string? CatalogId { get; }

    /// <summary>Initializes a new <see cref="A2uiCatalogError"/>.</summary>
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
