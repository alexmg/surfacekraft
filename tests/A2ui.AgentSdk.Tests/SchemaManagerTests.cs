using System.Text.Json.Nodes;
using A2ui.AgentSdk.BasicCatalog;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Schema;
using Microsoft.VisualBasic;

namespace A2ui.AgentSdk.Tests;

public sealed class SchemaManagerTests
{
    [Theory]
    [InlineData("0.8", "server_to_client.json")]
    [InlineData("0.8", "standard_catalog_definition.json")]
    [InlineData("0.9", "server_to_client.json")]
    [InlineData("0.9", "common_types.json")]
    [InlineData("0.9", "catalog.json")]
    [InlineData("0.9.1", "server_to_client.json")]
    [InlineData("0.9.1", "common_types.json")]
    [InlineData("0.9.1", "catalog.json")]
    [InlineData("1.0", "agent_to_renderer.json")]
    [InlineData("1.0", "common_types.json")]
    [InlineData("1.0", "catalog.json")]
    public void BundledResources_MatchExpectedManifestLogicalNames(string version, string filename)
    {
        var expectedLogicalName = $"A2ui.AgentSdk.assets.{version}.{filename}";
        var manifestNames = typeof(SchemaResourceLoader).Assembly.GetManifestResourceNames();
        Assert.Contains(expectedLogicalName, manifestNames);

        var loaded = SchemaResourceLoader.LoadFromBundledResource(version, filename);
        Assert.NotEmpty(loaded);
    }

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

    [Fact]
    public void Catalog_WithPruning_FiltersComponentsAndMessages()
    {
        var s2c = new JsonObject
        {
            ["$defs"] = new JsonObject
            {
                ["CreateSurfaceMessage"] = new JsonObject(),
                ["UpdateComponentsMessage"] = new JsonObject(),
                ["DeleteSurfaceMessage"] = new JsonObject(),
            },
        };
        var catalogSchema = new JsonObject
        {
            ["catalogId"] = "catalog.prune",
            ["components"] = new JsonObject
            {
                ["Text"] = new JsonObject { ["type"] = "object" },
                ["Button"] = new JsonObject { ["type"] = "object" },
            },
        };
        var catalog = new A2uiCatalog(A2uiVersion.V09, "prune", s2c, new JsonObject(), catalogSchema, ["customKey"]);

        var pruned = catalog.WithPruning(allowedComponents: ["Text"], allowedMessages: ["createSurface"]);

        Assert.Equal(["customKey"], pruned.CustomCuttableKeys);
        Assert.True(pruned.CatalogSchema["components"]!.AsObject().ContainsKey("Text"));
        Assert.False(pruned.CatalogSchema["components"]!.AsObject().ContainsKey("Button"));
    }

    [Fact]
    public void Catalog_RenderAsLlmInstructions_IncludesSchemaBlocks()
    {
        var catalog = BasicCatalog.BasicCatalog.GetConfig(A2uiVersion.V09).Catalog;
        var rendered = catalog.RenderAsLlmInstructions();

        Assert.Contains(A2uiConstants.A2uiSchemaBlockStart, rendered);
        Assert.Contains("### Server To Client Schema:", rendered);
        Assert.Contains("### Catalog Schema:", rendered);
        Assert.Contains(A2uiConstants.A2uiSchemaBlockEnd, rendered);
    }

    [Fact]
    public void Catalog_LoadExamples_LoadsFromDirectory()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"a2ui-ex-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var examplePath = Path.Combine(tempDir, "sample.json");
            File.WriteAllText(examplePath, """[{"version":"v0.9","createSurface":{"surfaceId":"s1","catalogId":"basic"}}]""");

            var catalog = BasicCatalog.BasicCatalog.GetConfig(A2uiVersion.V09).Catalog;
            var loaded = catalog.LoadExamples(tempDir, validate: false);

            Assert.Contains("sample", loaded);
            Assert.Contains("createSurface", loaded);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void SchemaModifiers_RemoveStrictValidation_StripsFalseAdditionalProperties()
    {
        var schema = new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["properties"] = new JsonObject
            {
                ["nested"] = new JsonObject
                {
                    ["type"] = "object",
                    ["additionalProperties"] = false,
                },
                ["open"] = new JsonObject
                {
                    ["type"] = "object",
                    ["additionalProperties"] = true,
                },
            },
        };

        var stripped = SchemaModifiers.RemoveStrictValidation(schema);

        Assert.False(stripped.ContainsKey("additionalProperties"));
        Assert.False(stripped["properties"]!["nested"]!.AsObject().ContainsKey("additionalProperties"));
        Assert.True(stripped["properties"]!["open"]!["additionalProperties"]!.GetValue<bool>());
    }

    private sealed class MemoryCatalogProvider(JsonObject schema) : IA2uiCatalogProvider
    {
        public JsonObject Load() => (JsonObject)schema.DeepClone();
    }
}
