using System.Text.Json.Nodes;
using A2UI.AgentSdk.A2A;
using A2UI.AgentSdk.AgentFramework;
using A2UI.AgentSdk.Core;

namespace A2UI.AgentSdk.Tests;

public sealed class PartConvertersTests
{
    [Fact]
    public void ToolToPartConverter_ConvertsValidatedToolResult()
    {
        var payload = new JsonArray
        {
            new JsonObject { ["id"] = "component-1" },
        };
        var toolResult = new Dictionary<string, object>
        {
            [SendA2uiToClientToolset.ValidatedA2uiJsonKey] = payload,
        };

        var part = ToolToPartConverter.ConvertFromToolResult(toolResult, A2uiVersion.V09);

        Assert.NotNull(part);
        Assert.True(A2uiA2a.IsA2uiPart(part!));
        var data = Assert.IsType<JsonArray>(part!.Data);
        Assert.Equal("component-1", data[0]!["id"]!.GetValue<string>());
    }

    [Fact]
    public void ToolToPartConverter_ReturnsNullWhenToolResultHasNoValidatedPayload()
    {
        var toolResult = new Dictionary<string, object>
        {
            [SendA2uiToClientToolset.ToolErrorKey] = "validation failed",
        };

        var part = ToolToPartConverter.ConvertFromToolResult(toolResult);

        Assert.Null(part);
    }

    [Fact]
    public void TextToPartConverter_ConvertText_ParsesTaggedContentIntoA2uiPart()
    {
        var converter = new TextToPartConverter(version: A2uiVersion.V09);

        var parts = converter.ConvertText("hello<a2ui-json>[{\"id\":\"x\"}]</a2ui-json>world");

        var part = Assert.Single(parts);
        Assert.True(A2uiA2a.IsA2uiPart(part));
        var data = Assert.IsType<JsonArray>(part.Data);
        Assert.Equal("x", data[0]!["id"]!.GetValue<string>());
    }

    [Fact]
    public void TextToPartConverter_ProcessChunk_ParsesStreamedTaggedContentIntoA2uiPart()
    {
        var converter = new TextToPartConverter(version: A2uiVersion.V09);

        var firstChunkParts = converter.ProcessChunk("hello<a2ui-json>[{\"id\":\"chunked\"}]");
        var secondChunkParts = converter.ProcessChunk("</a2ui-json>world");

        var allParts = firstChunkParts.Concat(secondChunkParts).ToList();
        var part = Assert.Single(allParts);
        Assert.True(A2uiA2a.IsA2uiPart(part));
        var data = Assert.IsType<JsonArray>(part.Data);
        Assert.Equal("chunked", data[0]!["id"]!.GetValue<string>());
    }
}
