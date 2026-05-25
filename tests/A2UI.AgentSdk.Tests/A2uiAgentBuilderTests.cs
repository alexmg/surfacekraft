using A2UI.AgentSdk.AgentFramework;
using A2UI.AgentSdk.BasicCatalog;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Schema;
using BundledBasicCatalog = A2UI.AgentSdk.BasicCatalog.BasicCatalog;

namespace A2UI.AgentSdk.Tests;

public sealed class A2uiAgentBuilderTests
{
    [Fact]
    public void A2uiAgentBuilder_TracksConfiguredValues()
    {
        var builder = new A2uiAgentBuilder()
            .WithA2uiVersion(A2uiVersion.V09)
            .WithCatalog(BundledBasicCatalog.GetConfig(A2uiVersion.V09))
            .WithSchemaModifier(SchemaModifiers.RemoveStrictValidation)
            .WithRoleDescription("role")
            .WithUiDescription("ui")
            .WithIncludeSchema()
            .WithIncludeExample()
            .WithValidateExamples();

        Assert.Equal(A2uiVersion.V09, builder.GetA2uiVersion());
        Assert.Single(builder.GetCatalogs());
        Assert.Single(builder.GetSchemaModifiers());
        Assert.Equal("role", builder.GetRoleDescription());
        Assert.Equal("ui", builder.GetUiDescription());
        Assert.True(builder.GetIncludeSchema());
        Assert.True(builder.GetIncludeExample());
        Assert.True(builder.GetValidateExamples());
    }

    [Fact]
    public void A2uiAgentBuilder_BuildsSystemPrompt()
    {
        var prompt = new A2uiAgentBuilder()
            .WithA2uiVersion(A2uiVersion.V09)
            .WithCatalog(BundledBasicCatalog.GetConfig(A2uiVersion.V09))
            .WithRoleDescription("You are a helpful assistant.")
            .WithUiDescription("Render a response.")
            .WithIncludeSchema()
            .BuildSystemPrompt();

        Assert.Contains("You are a helpful assistant.", prompt);
        Assert.Contains("## UI Description:", prompt);
        Assert.Contains(A2uiConstants.A2uiSchemaBlockStart, prompt);
    }

    [Fact]
    public void A2uiAgentBuilder_ThrowsWhenNoCatalogIsProvided()
    {
        var builder = new A2uiAgentBuilder()
            .WithA2uiVersion(A2uiVersion.V09);

        var exception = Assert.Throws<InvalidOperationException>(() => builder.BuildSchemaManager());

        Assert.Equal("At least one catalog is required.", exception.Message);
    }
}
