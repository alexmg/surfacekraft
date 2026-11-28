using System.Text.Json.Nodes;
using A2UI.AgentSdk.AgentFramework;
using A2UI.AgentSdk.BasicCatalog;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Schema;

using BundledBasicCatalog = A2UI.AgentSdk.BasicCatalog.BasicCatalog;

namespace A2UI.AgentSdk.AgentFramework.Tests;

public sealed class SendA2uiToClientToolsetTests
{
    private static A2uiCatalog CreateBasicV09Catalog() =>
        new A2uiSchemaManager(A2uiVersion.V09, [BundledBasicCatalog.GetConfig(A2uiVersion.V09)]).GetSelectedCatalog();

    [Fact]
    public void IsEnabled_DelegatesToConfiguredCallback()
    {
        var toolset = new SendA2uiToClientToolset(
            a2uiEnabled: ctx => ctx is true,
            a2uiCatalog: _ => CreateBasicV09Catalog(),
            a2uiExamples: _ => string.Empty);

        Assert.True(toolset.IsEnabled(true));
        Assert.False(toolset.IsEnabled(false));
        Assert.False(toolset.IsEnabled());
    }

    [Fact]
    public void BuildInstructions_IncludesExamplesOnlyWhenNonWhitespace()
    {
        var withoutExamples = new SendA2uiToClientToolset(
            a2uiEnabled: _ => true,
            a2uiCatalog: _ => CreateBasicV09Catalog(),
            a2uiExamples: _ => "   ");

        var withExamples = new SendA2uiToClientToolset(
            a2uiEnabled: _ => true,
            a2uiCatalog: _ => CreateBasicV09Catalog(),
            a2uiExamples: _ => "### ExamplePayload");

        var schemaOnly = withoutExamples.BuildInstructions();
        var combined = withExamples.BuildInstructions();

        Assert.Contains(A2uiConstants.A2uiSchemaBlockStart, schemaOnly);
        Assert.DoesNotContain("### ExamplePayload", schemaOnly, StringComparison.Ordinal);
        Assert.Contains("### ExamplePayload", combined, StringComparison.Ordinal);
    }

    [Fact]
    public void SendA2uiJsonToClient_ReturnsValidatedPayloadForValidV09Message()
    {
        var catalog = CreateBasicV09Catalog();
        var catalogId = catalog.CatalogId;
        var toolset = new SendA2uiToClientToolset(
            a2uiEnabled: _ => true,
            a2uiCatalog: _ => catalog,
            a2uiExamples: _ => string.Empty);

        var validJson = $$"""
            [
              { "version": "v0.9", "createSurface": { "surfaceId": "s1", "catalogId": "{{catalogId}}" } },
              { "version": "v0.9", "updateComponents": { "surfaceId": "s1", "components": [ { "id": "root", "component": "Text", "text": "Hello" } ] } }
            ]
            """;

        var result = toolset.SendA2uiJsonToClient(validJson);

        Assert.True(result.ContainsKey(SendA2uiToClientToolset.ValidatedA2uiJsonKey));
        Assert.False(result.ContainsKey(SendA2uiToClientToolset.ToolErrorKey));
        Assert.IsAssignableFrom<JsonNode>(result[SendA2uiToClientToolset.ValidatedA2uiJsonKey]);
    }

    [Fact]
    public void SendA2uiJsonToClient_ReturnsErrorKeyWhenJsonOrSchemaIsInvalid()
    {
        var toolset = new SendA2uiToClientToolset(
            a2uiEnabled: _ => true,
            a2uiCatalog: _ => CreateBasicV09Catalog(),
            a2uiExamples: _ => string.Empty);

        var malformedResult = toolset.SendA2uiJsonToClient("{not valid json");
        var invalidSchemaResult = toolset.SendA2uiJsonToClient("""[{"version":"v0.9","unknownMessage":{}}]""");

        Assert.True(malformedResult.ContainsKey(SendA2uiToClientToolset.ToolErrorKey));
        Assert.True(invalidSchemaResult.ContainsKey(SendA2uiToClientToolset.ToolErrorKey));
    }
}
