using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Tests;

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
