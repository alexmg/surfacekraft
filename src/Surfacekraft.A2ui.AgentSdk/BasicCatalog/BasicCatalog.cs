using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.BasicCatalog;

/// <summary>
/// Provides access to the bundled A2UI Basic Catalog across all supported protocol versions.
/// </summary>
public static class BasicCatalog
{
    /// <summary>Canonical catalog name (<c>"basic"</c>).</summary>
    public const string BasicCatalogName = "basic";

    /// <summary>Relative specification paths of the bundled basic catalog per <see cref="A2uiVersion"/>.</summary>
    public static readonly IReadOnlyDictionary<A2uiVersion, string> BasicCatalogPaths =
        new Dictionary<A2uiVersion, string>
        {
            [A2uiVersion.V08] = "specification/v0_8/json/standard_catalog_definition.json",
            [A2uiVersion.V09] = "specification/v0_9/catalogs/basic/catalog.json",
            [A2uiVersion.V091] = "specification/v0_9_1/catalogs/basic/catalog.json",
            [A2uiVersion.V10] = "specification/v1_0/catalogs/basic/catalog.json",
        };

    /// <summary>Loads the bundled Basic Catalog for the specified protocol version string.</summary>
    public static A2uiCatalog GetCatalog(string version) =>
        GetCatalog(A2uiVersionExtensions.ToProtocolVersion(version));

    /// <summary>Loads the bundled Basic Catalog for <paramref name="version"/>.</summary>
    public static A2uiCatalog GetCatalog(A2uiVersion version)
    {
        if (!BasicCatalogPaths.TryGetValue(version, out var specPath))
        {
            throw new InvalidOperationException($"Unsupported A2UI version: {version.Value()}");
        }

        var filename = Path.GetFileName(specPath);
        var rawResource = SchemaResourceLoader.LoadFromBundledResource(version.Value(), filename);
        var defaultCatalogId = rawResource[A2uiConstants.CatalogIdKey]?.GetValue<string>()
            ?? $"{A2uiConstants.BaseSchemaUrl}{specPath.Replace("/json/", "/")}";

        return A2uiCatalog.FromJson(
            rawResource,
            protocolVersion: version.CanonicalValue(),
            catalogId: defaultCatalogId);
    }

    /// <summary>Creates a <see cref="CatalogConfig"/> backed by <see cref="BundledCatalogProvider"/> for <paramref name="version"/>.</summary>
    public static CatalogConfig GetConfig(A2uiVersion version, string? examplesPath = null) =>
        new(BasicCatalogName, new BundledCatalogProvider(version), CatalogConfig.ResolveExamplesPath(examplesPath));
}
