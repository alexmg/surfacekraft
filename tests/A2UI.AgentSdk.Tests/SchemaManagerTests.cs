using System.Text.Json.Nodes;
using A2UI.AgentSdk.BasicCatalog;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Schema;
using Microsoft.VisualBasic;

namespace A2UI.AgentSdk.Tests;

public sealed class SchemaManagerTests
{
    [Fact]
    public void BasicCatalog_LoadsBundledCatalog()
    {
        var config = BasicCatalog.BasicCatalog.GetConfig(A2uiVersion.V09);
        var schema = config.Provider.Load();
        Assert.NotNull(schema["components"]);
        Assert.NotNull(schema["catalogId"]);
    }

    [Fact]
    public void SchemaManager_SelectsFirstMutualCatalog()
    {
        var catA = new JsonObject
        {
            ["catalogId"] = "catalog.a",
            ["components"] = new JsonObject { ["Text"] = new JsonObject() },
        };
        var catB = new JsonObject
        {
            ["catalogId"] = "catalog.b",
            ["components"] = new JsonObject { ["Button"] = new JsonObject() },
        };

        var manager = new A2uiSchemaManager(
            A2uiVersion.V09,
            [
                new CatalogConfig("a", new MemoryCatalogProvider(catA)),
                new CatalogConfig("b", new MemoryCatalogProvider(catB)),
            ]);

        var capabilities = new JsonObject
        {
            ["supportedCatalogIds"] = new JsonArray("catalog.b", "catalog.a"),
        };

        var selected = manager.GetSelectedCatalog(capabilities);
        Assert.Equal("catalog.b", selected.CatalogId);
    }

    [Fact]
    public void SchemaManager_GeneratesPromptWithSchemaBlock()
    {
        var manager = new A2uiSchemaManager(A2uiVersion.V09, [BasicCatalog.BasicCatalog.GetConfig(A2uiVersion.V09)]);
        var prompt = manager.GenerateSystemPrompt(
            roleDescription: "You are a helpful assistant.",
            includeSchema: true);

        Assert.Contains(A2uiConstants.A2uiSchemaBlockStart, prompt);
        Assert.Contains("Server To Client Schema", prompt);
    }

    private sealed class MemoryCatalogProvider(JsonObject schema) : IA2uiCatalogProvider
    {
        public JsonObject Load() => (JsonObject)schema.DeepClone();
    }
}
