using System.Text.Json.Nodes;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Schema;

namespace A2UI.AgentSdk.BasicCatalog;

public sealed class BundledCatalogProvider(A2uiVersion version) : CatalogProvider, IA2uiCatalogProvider
{
    public override A2uiCatalog Load() => BasicCatalog.GetCatalog(version);

    JsonObject IA2uiCatalogProvider.Load()
    {
        if (!BasicCatalog.BasicCatalogPaths.TryGetValue(version, out var specPath))
        {
            throw new InvalidOperationException($"Unsupported A2UI version: {version.Value()}");
        }

        var filename = Path.GetFileName(specPath);
        var resource = SchemaResourceLoader.LoadFromBundledResource(version.Value(), filename);

        if (resource[A2uiConstants.CatalogIdKey] is null)
        {
            resource[A2uiConstants.CatalogIdKey] = $"{A2uiConstants.BaseSchemaUrl}{specPath.Replace("/json/", "/")}";
        }

        resource["$schema"] ??= "https://json-schema.org/draft/2020-12/schema";
        return resource;
    }
}

public static class BasicCatalog
{
    public const string BasicCatalogName = "basic";

    public static readonly IReadOnlyDictionary<A2uiVersion, string> BasicCatalogPaths =
        new Dictionary<A2uiVersion, string>
        {
            [A2uiVersion.V08] = "specification/v0_8/json/standard_catalog_definition.json",
            [A2uiVersion.V09] = "specification/v0_9/catalogs/basic/catalog.json",
            [A2uiVersion.V091] = "specification/v0_9_1/catalogs/basic/catalog.json",
            [A2uiVersion.V10] = "specification/v1_0/catalogs/basic/catalog.json",
        };

    public static A2uiCatalog GetCatalog(string version) =>
        GetCatalog(A2uiVersionExtensions.ToProtocolVersion(version));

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

    public static CatalogConfig GetConfig(A2uiVersion version, string? examplesPath = null) =>
        new(BasicCatalogName, new BundledCatalogProvider(version), CatalogConfig.ResolveExamplesPath(examplesPath));
}
