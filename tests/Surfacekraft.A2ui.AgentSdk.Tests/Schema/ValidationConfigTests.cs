using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Tests;

public sealed class ValidationConfigTests
{
    [Fact]
    public void StrictConfig_HasAllChecksEnabled()
    {
        var config = ValidationConfig.Strict;
        Assert.True(config.StrictIntegrity);
        Assert.True(config.ValidateTopology);
        Assert.True(config.ValidateRecursionAndPaths);
    }

    [Fact]
    public void RelaxedConfig_DisablesStrictIntegrity()
    {
        var config = ValidationConfig.Relaxed;
        Assert.False(config.StrictIntegrity);
        Assert.True(config.ValidateTopology);
        Assert.True(config.ValidateRecursionAndPaths);
    }

    [Fact]
    public void Validator_DefaultsToStrict()
    {
        var s2c = new JsonObject
        {
            ["$defs"] = new JsonObject(),
        };
        var catalogSchema = new JsonObject
        {
            ["catalogId"] = "test.c",
        };
        var catalog = new A2uiCatalog(A2uiVersion.V09, "test", s2c, new JsonObject(), catalogSchema);

        var validator = new A2uiValidator(catalog);

        var payload = JsonNode.Parse(
            """
            [{"version":"v0.9","createSurface":{"surfaceId":"main"}},
             {"version":"v0.9","updateComponents":{"surfaceId":"main","components":[
                {"id":"root","component":"Column"},
                {"id":"root","component":"Text"}
             ]}}]
            """)!;

        // Without config (defaults to Strict), duplicate IDs should fail
        var ex = Assert.Throws<InvalidOperationException>(() => validator.Validate(payload));
        Assert.Contains("Duplicate component ID", ex.Message);
    }

    [Fact]
    public void Validator_AcceptsRelaxedConfigWithOrphanedComponents()
    {
        var catalog = CreateTestCatalog();
        var validator = new A2uiValidator(catalog);

        // Relaxed validation should not enforce topology
        var payload = JsonNode.Parse(
            """
            [{"version":"v0.9","createSurface":{"surfaceId":"main"}},
             {"version":"v0.9","updateComponents":{"surfaceId":"main","components":[
                {"id":"root","component":"Column"},
                {"id":"child1","component":"Text","text":"orphaned but ok"}
             ]}}]
            """)!;

        // Should not throw with Relaxed config (topology checking still works but strict integrity is off)
        validator.Validate(payload, config: ValidationConfig.Relaxed);
    }

    private static A2uiCatalog CreateTestCatalog()
    {
        var s2c = new JsonObject
        {
            ["$defs"] = new JsonObject
            {
                ["CreateSurfaceMessage"] = new JsonObject(),
                ["UpdateComponentsMessage"] = new JsonObject(),
            },
        };
        var catalogSchema = new JsonObject
        {
            ["catalogId"] = "test.c",
            ["components"] = new JsonObject
            {
                ["Column"] = new JsonObject(),
                ["Text"] = new JsonObject(),
            },
        };
        return new A2uiCatalog(A2uiVersion.V09, "test", s2c, new JsonObject(), catalogSchema);
    }

    [Fact]
    public void DataModel_ParsePath_RejectsInvalidJsonPointer_ThrowsA2uiValidationError()
    {
        var ex1 = Assert.Throws<A2uiValidationError>(() => DataModel.ParsePath("not_a_pointer"));
        Assert.Equal("VALIDATION_FAILED", ex1.Code);
        Assert.Equal("/path", ex1.Path);
        Assert.Contains("path", ex1.Message, StringComparison.OrdinalIgnoreCase);

        var ex2 = Assert.Throws<A2uiValidationError>(() => DataModel.ParsePath("/invalid~2escape"));
        Assert.Equal("VALIDATION_FAILED", ex2.Code);
        Assert.Equal("/path", ex2.Path);
    }

    [Fact]
    public void PayloadValidator_RejectsAdditionalComponentProperties_InStrictMode()
    {
        var catalog = BasicCatalog.BasicCatalog.GetCatalog(A2uiVersion.V10);
        var validator = new PayloadValidator(catalog, ValidationConfig.Strict);

        var comp = new JsonObject
        {
            ["id"] = "root",
            ["component"] = "Text",
            ["text"] = "Hello",
            ["unknownExtraProp"] = true,
        };

        var ex = Assert.Throws<A2uiValidationError>(() => validator.ValidateComponent(comp, componentIndex: 0, surfaceId: "main"));
        Assert.Equal("/components/0/unknownExtraProp", ex.Path);
        Assert.Equal("main", ex.SurfaceId);
        Assert.Contains("unknownExtraProp", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}
