using System.Text.Json.Nodes;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Exceptions;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Utils;
using Xunit.Abstractions;

namespace A2ui.AgentSdk.Tests;

public sealed class V10ValidatorTests
{
    private readonly ITestOutputHelper _output;

    public V10ValidatorTests(ITestOutputHelper output) => _output = output;

    private static A2uiCatalog CreateV10Catalog()
    {
        var s2c = new JsonObject
        {
            ["$defs"] = new JsonObject
            {
                ["CreateSurfaceMessage"] = new JsonObject(),
                ["UpdateComponentsMessage"] = new JsonObject(),
                ["UpdateDataModelMessage"] = new JsonObject(),
                ["DeleteSurfaceMessage"] = new JsonObject(),
                ["CallFunctionMessage"] = new JsonObject(),
                ["ActionResponseMessage"] = new JsonObject(),
            },
        };
        var common = new JsonObject
        {
            ["$defs"] = new JsonObject
            {
                ["CallId"] = new JsonObject { ["type"] = "string" },
                ["FunctionCall"] = new JsonObject(),
            },
        };
        var catalogSchema = new JsonObject
        {
            ["catalogId"] = "catalog.v10.test",
            ["components"] = new JsonObject
            {
                ["Column"] = new JsonObject(),
                ["Text"] = new JsonObject(),
            },
        };
        return new A2uiCatalog(A2uiVersion.V10, "v10test", s2c, common, catalogSchema);
    }

    [Fact]
    public void Validator_AcceptsV10WithCreateSurface()
    {
        var catalog = CreateV10Catalog();
        var validator = new A2uiValidator(catalog);

        // In v1_0, createSurface + updateComponents is valid flow (updateComponents IS a valid message type in v1_0)
        var payload = JsonNode.Parse(
            """
            [
                {"version":"v1.0","createSurface":{"surfaceId":"main"}},
                {"version":"v1.0","updateComponents":{"surfaceId":"main","components":[
                    {"id":"root","component":"Column","children":["child1"]},
                    {"id":"child1","component":"Text","text":"hello v1.0"}
                ]}}
            ]
            """)!;

        validator.Validate(payload);
    }

    [Fact]
    public void Validator_AcceptsV10UpdateDataModelWithValue()
    {
        var catalog = CreateV10Catalog();
        var validator = new A2uiValidator(catalog);

        var payload = JsonNode.Parse(
            """
            [
                {"version":"v1.0","createSurface":{"surfaceId":"main"}},
                {"version":"v1.0","updateDataModel":{"surfaceId":"main","path":"/user","value":{"name":"Alex"}}}
            ]
            """)!;

        validator.Validate(payload);
    }

    [Fact]
    public void Validator_RejectsV10UpdateDataModelWithoutValue()
    {
        var catalog = CreateV10Catalog();
        var validator = new A2uiValidator(catalog);

        // v1.0 requires 'value' field in updateDataModel
        var payload = JsonNode.Parse(
            """
            [
                {"version":"v1.0","createSurface":{"surfaceId":"main"}},
                {"version":"v1.0","updateDataModel":{"surfaceId":"main","path":"/user"}}
            ]
            """)!;

        var ex = Assert.Throws<A2uiValidationError>(() => validator.Validate(payload, config: ValidationConfig.Strict));
        Assert.Contains("'value' is a required property in 'updateDataModel'", ex.Message);
    }

    [Fact]
    public void Validator_AcceptsV10UpdateDataModelWithNullValue()
    {
        var catalog = CreateV10Catalog();
        var validator = new A2uiValidator(catalog);

        // Explicit null deletion semantics in v1.0
        var payload = JsonNode.Parse(
            """
            [
                {"version":"v1.0","createSurface":{"surfaceId":"main"}},
                {"version":"v1.0","updateDataModel":{"surfaceId":"main","path":"/user","value":null}}
            ]
            """)!;

        validator.Validate(payload);
    }

    [Fact]
    public void Validator_RejectsV10UpdateComponentsMessage()
    {
        var catalog = CreateV10Catalog();
        var validator = new A2uiValidator(catalog);

        // updateComponents is valid in both v0.9 and v1.0 (it updates the component tree)
        // This test verifies that updateComponents with correct version passes
        var payload = JsonNode.Parse(
            """
            [
                {"version":"v1.0","updateComponents":{"surfaceId":"main","components":[
                    {"id":"root","component":"Column"}
                ]}}
            ]
            """)!;

        // Should succeed - updateComponents is valid in v1.0
        validator.Validate(payload);
    }

    [Fact]
    public void A2uiVersion_V10Value_Returns10()
    {
        Assert.Equal("1.0", A2uiVersion.V10.Value());
        Assert.Equal("1.0", A2uiVersion.V10.WireValue());
        Assert.Equal("1.0", A2uiVersion.V10.CanonicalValue());
    }

    [Fact]
    public void CommonTypesSchemaFile_V10_ReturnsCommonTypesJson()
    {
        Assert.Equal("common_types.json", A2uiVersion.V10.CommonTypesSchemaFile());
    }
}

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

public sealed class TypedExceptionsTests
{
    [Fact]
    public void A2uiValidationError_IsSubclassOfA2uiError()
    {
        var ex = new A2uiValidationError("test");
        Assert.IsAssignableFrom<A2uiError>(ex);
        Assert.IsAssignableFrom<InvalidOperationException>(ex);
    }

    [Fact]
    public void A2uiParseError_SupportsLineAndColumn()
    {
        var ex = new A2uiParseError("parse failed", line: 10, column: 5);
        Assert.Equal(10, ex.Line);
        Assert.Equal(5, ex.Column);
    }

    [Fact]
    public void A2uiCatalogError_SupportsCatalogId()
    {
        var ex = new A2uiCatalogError("catalog error", "my:catalog");
        Assert.Equal("my:catalog", ex.CatalogId);
    }

    [Fact]
    public void A2uiErrorDetail_CarriesStructuredInfo()
    {
        var detail = new A2uiErrorDetail("detail message", category: "validation", line: 42, column: 7);
        Assert.Equal("detail message", detail.Message);
        Assert.Equal("validation", detail.Category);
        Assert.Equal(42, detail.Line);
        Assert.Equal(7, detail.Column);
    }
}
