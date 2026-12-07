namespace Surfacekraft.A2ui.AgentSdk.Builder;

/// <summary>
/// Binds a default A2UI v1.0 <c>@catalogId</c> on a custom <see cref="V10.ComponentBuilderNode"/> subclass.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class DefaultCatalogIdAttribute : Attribute
{
    /// <summary>Initializes a new <see cref="DefaultCatalogIdAttribute"/> with <paramref name="catalogId"/>.</summary>
    public DefaultCatalogIdAttribute(string catalogId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogId);
        CatalogId = catalogId;
    }

    /// <summary>Gets the default v1.0 catalog identifier.</summary>
    public string CatalogId { get; }
}
