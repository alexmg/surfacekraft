using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.BasicCatalog;

/// <summary>
/// <see cref="CatalogProvider"/> loading the bundled A2UI Basic Catalog embedded in <c>Surfacekraft.A2ui.AgentSdk</c>.
/// </summary>
/// <param name="version">Target A2UI protocol version to load.</param>
public sealed class BundledCatalogProvider(A2uiVersion version) : CatalogProvider, IA2uiCatalogProvider
{
    /// <inheritdoc />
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
