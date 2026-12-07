using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.A2a;
using Surfacekraft.A2ui.AgentSdk.Core;

namespace Surfacekraft.A2ui.AgentSdk.AgentFramework.Tests;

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
        var data = Assert.IsType<JsonObject>(part!.Data);
        Assert.Equal("component-1", data["id"]!.GetValue<string>());
    }

    [Fact]
    public void ToolToPartConverter_ConvertFromToolResultParts_EmitsOnePartPerMessage()
    {
        var payload = new JsonArray
        {
            new JsonObject { ["id"] = "component-1" },
            new JsonObject { ["id"] = "component-2" },
        };
        var toolResult = new Dictionary<string, object>
        {
            [SendA2uiToClientToolset.ValidatedA2uiJsonKey] = payload,
        };

        var parts = ToolToPartConverter.ConvertFromToolResultParts(toolResult, A2uiVersion.V091);

        Assert.Equal(2, parts.Count);
        Assert.Equal("component-1", Assert.IsType<JsonObject>(parts[0].Data)["id"]!.GetValue<string>());
        Assert.Equal("component-2", Assert.IsType<JsonObject>(parts[1].Data)["id"]!.GetValue<string>());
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
        var data = Assert.IsType<JsonObject>(part.Data);
        Assert.Equal("x", data["id"]!.GetValue<string>());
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
        var data = Assert.IsType<JsonObject>(part.Data);
        Assert.Equal("chunked", data["id"]!.GetValue<string>());
    }
}
