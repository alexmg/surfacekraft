using System.Text.Json.Nodes;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Schema;

namespace A2ui.AgentSdk.BasicCatalog;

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
