using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Tests;

public sealed class ValidatorTests
{
    [Fact]
    public void Validator_AcceptsSimpleV09Payload()
    {
        var catalog = CreateCatalog();
        var validator = new A2uiValidator(catalog);

        var payload = JsonNode.Parse(
            """
            [
                            {"version":"v0.9","createSurface":{"surfaceId":"main"}},
              {"version":"v0.9","updateComponents":{"surfaceId":"main","components":[
                {"id":"root","component":"Column","children":["child1"]},
                {"id":"child1","component":"Text","text":"hello"}
              ]}}
            ]
            """)!;

        validator.Validate(payload);
    }

    [Fact]
    public void Validator_RejectsDuplicateComponentIds()
    {
        var catalog = CreateCatalog();
        var validator = new A2uiValidator(catalog);

        var payload = JsonNode.Parse(
            """
            [
                            {"version":"v0.9","createSurface":{"surfaceId":"main"}},
              {"version":"v0.9","updateComponents":{"surfaceId":"main","components":[
                {"id":"root","component":"Column"},
                {"id":"root","component":"Text"}
              ]}}
            ]
            """)!;

        var ex = Assert.Throws<InvalidOperationException>(() => validator.Validate(payload));
        Assert.Contains("Duplicate component ID", ex.Message);
    }

    private static A2uiCatalog CreateCatalog()
    {
        var s2c = new JsonObject
        {
            ["$defs"] = new JsonObject
            {
                ["CreateSurfaceMessage"] = new JsonObject(),
                ["UpdateComponentsMessage"] = new JsonObject(),
                ["UpdateDataModelMessage"] = new JsonObject(),
                ["DeleteSurfaceMessage"] = new JsonObject(),
            },
        };
        var common = new JsonObject();
        var catalogSchema = new JsonObject
        {
            ["catalogId"] = "catalog.test",
            ["components"] = new JsonObject
            {
                ["Column"] = new JsonObject(),
                ["Text"] = new JsonObject(),
            },
        };
        return new A2uiCatalog(A2uiVersion.V09, "test", s2c, common, catalogSchema);
    }
}
