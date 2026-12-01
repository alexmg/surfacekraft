namespace A2ui.AgentSdk.Builder;

/// <summary>
/// Binds a default A2UI v1.0 <c>@catalogId</c> on a custom <see cref="V10.ComponentBuilderNode"/> subclass.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class DefaultCatalogIdAttribute : Attribute
{
    public DefaultCatalogIdAttribute(string catalogId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogId);
        CatalogId = catalogId;
    }

    public string CatalogId { get; }
}
