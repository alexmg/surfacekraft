using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Parser;

namespace Surfacekraft.A2ui.AgentSdk.Tests;

public sealed class ParserTests
{
    [Fact]
    public void ParseResponseToParts_ParsesTextAndA2uiBlock()
    {
        const string content = "Hello\n<a2ui-json>[{\"id\":\"test\"}]</a2ui-json>\nGoodbye";

        var parts = Surfacekraft.A2ui.AgentSdk.Parser.A2uiResponseParser.ParseResponseToParts(content);

        Assert.Equal(2, parts.Count);
        Assert.Equal("Hello", parts[0].Text);
        Assert.NotNull(parts[0].A2uiJson);
        Assert.Equal("test", parts[0].A2uiJson![0]!["id"]!.GetValue<string>());
        Assert.Equal("Goodbye", parts[1].Text);
        Assert.Null(parts[1].A2uiJson);
    }

    [Fact]
    public void ParseResponseToParts_ThrowsForMissingTags()
    {
        var ex = Assert.Throws<A2uiParseError>(() => Surfacekraft.A2ui.AgentSdk.Parser.A2uiResponseParser.ParseResponseToParts("only text"));
        Assert.Contains("not found in response", ex.Message);
    }

    [Fact]
    public void PayloadFixer_RemovesTrailingCommasAndWrapsObjects()
    {
        var fixedPayload = PayloadFixer.ParseAndFix("{\"type\":\"Text\",\"text\":\"Hello\",}");
        Assert.Single(fixedPayload);
        Assert.Equal("Text", fixedPayload[0]!["type"]!.GetValue<string>());
    }

    [Fact]
    public void DirectJsonParser_UnwrapHandlesTrailingBackslashAtEndOfInput()
    {
        var catalog = new Surfacekraft.A2ui.AgentSdk.BasicCatalog.BundledCatalogProvider(A2uiVersion.V10).Load();
        var parser = new Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson.DirectJsonParser([catalog]);

        var parts = parser.Unwrap("<a2ui-json>{\"text\":\"unterminated\\");

        Assert.Single(parts);
        Assert.False(parts[0].IsFinal);
    }
}
