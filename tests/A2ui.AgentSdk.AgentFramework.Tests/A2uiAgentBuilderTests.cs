using System.Text.Json.Nodes;
using A2ui.AgentSdk.AgentFramework;
using A2ui.AgentSdk.BasicCatalog;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Schema;
using BundledBasicCatalog = A2ui.AgentSdk.BasicCatalog.BasicCatalog;

namespace A2ui.AgentSdk.AgentFramework.Tests;

public sealed class A2uiAgentBuilderTests
{
    private static readonly CatalogConfig BasicCatalogConfig = BundledBasicCatalog.GetConfig(A2uiVersion.V09);
    private static readonly string BasicCatalogId = BasicCatalogConfig.Provider.Load()[A2uiConstants.CatalogIdKey]!.GetValue<string>();

    [Fact]
    public void A2uiAgentBuilder_TracksConfiguredValues()
    {
        var clientUiCapabilities = new JsonObject
        {
            [A2uiConstants.SupportedCatalogIdsKey] = new JsonArray(BasicCatalogId),
        };

        var builder = new A2uiAgentBuilder()
            .WithA2uiVersion(A2uiVersion.V09)
            .WithCatalog(BasicCatalogConfig)
            .WithSchemaModifier(SchemaModifiers.RemoveStrictValidation)
            .WithRoleDescription("role")
            .WithWorkflowDescription("workflow")
            .WithUiDescription("ui")
            .WithClientUiCapabilities(clientUiCapabilities)
            .WithAllowedComponent("text")
            .WithAllowedMessage("render")
            .WithAcceptsInlineCatalogs()
            .WithIncludeSchema()
            .WithIncludeExamples()
            .WithValidateExamples();

        Assert.Equal(A2uiVersion.V09, builder.GetA2uiVersion());
        Assert.Single(builder.GetCatalogs());
        Assert.Single(builder.GetSchemaModifiers());
        Assert.Equal("role", builder.GetRoleDescription());
        Assert.Equal("workflow", builder.GetWorkflowDescription());
        Assert.Equal("ui", builder.GetUiDescription());
        Assert.NotNull(builder.GetClientUiCapabilities());
        Assert.Single(builder.GetAllowedComponents());
        Assert.Single(builder.GetAllowedMessages());
        Assert.True(builder.GetAcceptsInlineCatalogs());
        Assert.True(builder.GetIncludeSchema());
        Assert.True(builder.GetIncludeExamples());
        Assert.True(builder.GetValidateExamples());
    }

    [Fact]
    public void A2uiAgentBuilder_BuildsSystemPrompt()
    {
        var prompt = new A2uiAgentBuilder()
            .WithA2uiVersion(A2uiVersion.V09)
            .WithCatalog(BasicCatalogConfig)
            .WithRoleDescription("You are a helpful assistant.")
            .WithUiDescription("Render a response.")
            .WithIncludeSchema()
            .BuildSystemPrompt();

        Assert.Contains("You are a helpful assistant.", prompt);
        Assert.Contains("## Workflow Description:", prompt);
        Assert.Contains("## UI Description:", prompt);
        Assert.Contains(A2uiConstants.A2uiSchemaBlockStart, prompt);
    }

    [Fact]
    public void A2uiAgentBuilder_PassesClientCapabilitiesAndFiltersToSchemaManager()
    {
        var bundledCatalog = BasicCatalogConfig.Provider.Load();
        var allowedComponent = bundledCatalog[A2uiConstants.CatalogComponentsKey]!
            .AsObject()
            .First()
            .Key;
        var disallowedComponent = bundledCatalog[A2uiConstants.CatalogComponentsKey]!
            .AsObject()
            .Skip(1)
            .First()
            .Key;
        var allowedMessage = new A2uiSchemaManager(A2uiVersion.V09, [BasicCatalogConfig])
            .GetSelectedCatalog()
            .ServerToClientSchema["$defs"]!
            .AsObject()
            .First()
            .Key;

        var prompt = new A2uiAgentBuilder()
            .WithA2uiVersion(A2uiVersion.V09)
            .WithCatalog(BasicCatalogConfig)
            .WithRoleDescription("You are a helpful assistant.")
            .WithWorkflowDescription("Only render text responses.")
            .WithClientUiCapabilities(new JsonObject
            {
                [A2uiConstants.SupportedCatalogIdsKey] = new JsonArray(BasicCatalogId),
            })
            .WithAllowedComponents([allowedComponent])
            .WithAllowedMessages([allowedMessage])
            .WithIncludeSchema()
            .BuildSystemPrompt();

        Assert.Contains("Only render text responses.", prompt);
        Assert.Contains(allowedComponent, prompt);
        Assert.DoesNotContain(disallowedComponent, prompt, StringComparison.Ordinal);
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
