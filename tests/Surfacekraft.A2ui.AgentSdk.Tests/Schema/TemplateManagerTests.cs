using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Tests;

public sealed class TemplateManagerTests
{
    private static readonly A2uiTemplateManager.UiTemplate TemplateA =
        new("catalog.a", "## A Instructions", "Example A");

    private static readonly A2uiTemplateManager.UiTemplate TemplateB =
        new("catalog.b", "## B Instructions", "Example B");

    private static readonly A2uiTemplateManager.UiTemplate TemplateNoExamples =
        new("catalog.noex", "## No Examples Instructions");

    [Fact]
    public void Constructor_ThrowsWhenTemplatesEmpty()
    {
        var exception = Assert.Throws<ArgumentException>(
            () => new A2uiTemplateManager([]));
        Assert.Equal("templates", exception.ParamName);
    }

    [Fact]
    public void Constructor_ThrowsWhenTemplatesNull()
    {
        Assert.Throws<ArgumentNullException>(
            () => new A2uiTemplateManager(null!));
    }

    [Fact]
    public void TemplateNames_ReturnsAllNames()
    {
        var manager = new A2uiTemplateManager([TemplateA, TemplateB]);
        Assert.Equal(["catalog.a", "catalog.b"], manager.TemplateNames);
    }

    [Fact]
    public void GenerateSystemPrompt_ContainsRoleDescription()
    {
        var manager = new A2uiTemplateManager([TemplateA]);
        var prompt = manager.GenerateSystemPrompt("You are a helpful assistant.");
        Assert.Contains("You are a helpful assistant.", prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_ContainsDefaultWorkflowRules()
    {
        var manager = new A2uiTemplateManager([TemplateA]);
        var prompt = manager.GenerateSystemPrompt("Role.");
        Assert.Contains("## Workflow Description:", prompt);
        Assert.Contains(A2uiConstants.DefaultWorkflowRules, prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_AppendsWorkflowDescription()
    {
        var manager = new A2uiTemplateManager([TemplateA]);
        var prompt = manager.GenerateSystemPrompt("Role.", workflowDescription: "Keep it brief.");
        Assert.Contains("Keep it brief.", prompt);
        Assert.Contains(A2uiConstants.DefaultWorkflowRules, prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_IncludesUiDescriptionWhenProvided()
    {
        var manager = new A2uiTemplateManager([TemplateA]);
        var prompt = manager.GenerateSystemPrompt("Role.", uiDescription: "Render a table.");
        Assert.Contains("## UI Description:", prompt);
        Assert.Contains("Render a table.", prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_OmitsUiDescriptionSectionWhenEmpty()
    {
        var manager = new A2uiTemplateManager([TemplateA]);
        var prompt = manager.GenerateSystemPrompt("Role.");
        Assert.DoesNotContain("## UI Description:", prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_IncludesInstructionsWhenIncludeSchemaTrue()
    {
        var manager = new A2uiTemplateManager([TemplateA]);
        var prompt = manager.GenerateSystemPrompt("Role.", includeSchema: true);
        Assert.Contains("## A Instructions", prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_OmitsInstructionsWhenIncludeSchemaFalse()
    {
        var manager = new A2uiTemplateManager([TemplateA]);
        var prompt = manager.GenerateSystemPrompt("Role.", includeSchema: false);
        Assert.DoesNotContain("## A Instructions", prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_IncludesExamplesWhenIncludeExamplesTrue()
    {
        var manager = new A2uiTemplateManager([TemplateA]);
        var prompt = manager.GenerateSystemPrompt("Role.", includeExamples: true);
        Assert.Contains("### Examples:", prompt);
        Assert.Contains("Example A", prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_OmitsExamplesSectionWhenIncludeExamplesFalse()
    {
        var manager = new A2uiTemplateManager([TemplateA]);
        var prompt = manager.GenerateSystemPrompt("Role.", includeExamples: false);
        Assert.DoesNotContain("### Examples:", prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_OmitsExamplesSectionWhenTemplateHasNoExamples()
    {
        var manager = new A2uiTemplateManager([TemplateNoExamples]);
        var prompt = manager.GenerateSystemPrompt("Role.", includeExamples: true);
        Assert.DoesNotContain("### Examples:", prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_SelectsFirstTemplateByDefault()
    {
        var manager = new A2uiTemplateManager([TemplateA, TemplateB]);
        var prompt = manager.GenerateSystemPrompt("Role.", includeSchema: true);
        Assert.Contains("## A Instructions", prompt);
        Assert.DoesNotContain("## B Instructions", prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_SelectsFirstTemplateWhenNoClientCapabilities()
    {
        var manager = new A2uiTemplateManager([TemplateA, TemplateB]);
        var prompt = manager.GenerateSystemPrompt("Role.", clientUiCapabilities: null, includeSchema: true);
        Assert.Contains("## A Instructions", prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_SelectsFirstTemplateWhenClientHasNoSupportedIds()
    {
        var manager = new A2uiTemplateManager([TemplateA, TemplateB]);
        var capabilities = new JsonObject();
        var prompt = manager.GenerateSystemPrompt("Role.", clientUiCapabilities: capabilities, includeSchema: true);
        Assert.Contains("## A Instructions", prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_SelectsMatchingTemplateFromSupportedCatalogIds()
    {
        var manager = new A2uiTemplateManager([TemplateA, TemplateB]);
        var capabilities = new JsonObject
        {
            [A2uiConstants.SupportedCatalogIdsKey] = new JsonArray("catalog.b"),
        };
        var prompt = manager.GenerateSystemPrompt("Role.", clientUiCapabilities: capabilities, includeSchema: true);
        Assert.Contains("## B Instructions", prompt);
        Assert.DoesNotContain("## A Instructions", prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_SelectsFirstMutualCatalogInPreferenceOrder()
    {
        var manager = new A2uiTemplateManager([TemplateA, TemplateB]);
        var capabilities = new JsonObject
        {
            [A2uiConstants.SupportedCatalogIdsKey] = new JsonArray("catalog.b", "catalog.a"),
        };
        var prompt = manager.GenerateSystemPrompt("Role.", clientUiCapabilities: capabilities, includeSchema: true);
        Assert.Contains("## B Instructions", prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_FallsBackToFirstTemplateWhenNoMatchFound()
    {
        var manager = new A2uiTemplateManager([TemplateA, TemplateB]);
        var capabilities = new JsonObject
        {
            [A2uiConstants.SupportedCatalogIdsKey] = new JsonArray("catalog.unknown"),
        };
        var prompt = manager.GenerateSystemPrompt("Role.", clientUiCapabilities: capabilities, includeSchema: true);
        Assert.Contains("## A Instructions", prompt);
    }

    [Fact]
    public void GenerateSystemPrompt_AllowedComponentsAndMessagesAreNoOps()
    {
        var manager = new A2uiTemplateManager([TemplateA]);
        // Passing these should not throw and should produce the same prompt.
        var promptWithFilters = manager.GenerateSystemPrompt(
            "Role.",
            includeSchema: true,
            allowedComponents: ["Button"],
            allowedMessages: ["surfaceUpdate"]);
        var promptWithout = manager.GenerateSystemPrompt("Role.", includeSchema: true);
        Assert.Equal(promptWithout, promptWithFilters);
    }
}
