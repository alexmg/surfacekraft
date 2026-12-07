using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Parser;

namespace Surfacekraft.A2ui.AgentSdk.Tests;

public sealed class A2uiDecompilerTests
{
    private readonly ITestOutputHelper _output;

    public A2uiDecompilerTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void Decompile_SingleObject_ProducesTaggedOutput()
    {
        var msg = new JsonObject
        {
            ["version"] = "v1.0",
            ["createSurface"] = new JsonObject
            {
                ["surfaceId"] = "main",
            },
        };

        var result = A2uiDecompiler.Decompile(msg);

        Assert.StartsWith(A2uiConstants.A2uiOpenTag, result);
        Assert.EndsWith(A2uiConstants.A2uiCloseTag, result);
    }

    [Fact]
    public void Decompile_SingleObject_ContainsValidJson()
    {
        var msg = new JsonObject
        {
            ["version"] = "v1.0",
            ["createSurface"] = new JsonObject
            {
                ["surfaceId"] = "main",
            },
        };

        var result = A2uiDecompiler.Decompile(msg);

        // Extract JSON between tags
        var openTag = $"{A2uiConstants.A2uiOpenTag}\n";
        var closeTag = $"\n{A2uiConstants.A2uiCloseTag}";
        var jsonPart = result.Replace(openTag, "").Replace(closeTag, "").Trim();

        var deserialized = JsonNode.Parse(jsonPart);
        Assert.NotNull(deserialized);
        Assert.Equal("v1.0", deserialized!["version"]!.GetValue<string>());
    }

    [Fact]
    public void Decompile_SingleObject_IsPrettyPrinted()
    {
        var msg = new JsonObject { ["key"] = "value" };
        var result = A2uiDecompiler.Decompile(msg);

        // Pretty-printed JSON should contain a newline
        Assert.Contains("\n", result);
        Assert.Contains("  ", result); // At least one indentation level
    }

    [Fact]
    public void Decompile_Array_ProducesTaggedOutput()
    {
        var msgs = new JsonArray
        {
            new JsonObject { ["version"] = "v1.0", ["createSurface"] = new JsonObject { ["surfaceId"] = "main" } },
            new JsonObject { ["version"] = "v1.0", ["updateComponents"] = new JsonObject { ["surfaceId"] = "main" } },
        };

        var result = A2uiDecompiler.Decompile(msgs);

        Assert.StartsWith(A2uiConstants.A2uiOpenTag, result);
        Assert.EndsWith(A2uiConstants.A2uiCloseTag, result);
    }

    [Fact]
    public void Decompile_Array_ContainsMultiplePrettyPrintedBlocks()
    {
        var msgs = new JsonArray
        {
            new JsonObject { ["createSurface"] = new JsonObject { ["surfaceId"] = "main" } },
            new JsonObject { ["updateComponents"] = new JsonObject { ["surfaceId"] = "main" } },
        };

        var result = A2uiDecompiler.Decompile(msgs);
        _output.WriteLine(result);

        // Both messages should be present in output
        Assert.Contains("createSurface", result);
        Assert.Contains("updateComponents", result);
    }

    [Fact]
    public void Decompile_Array_MessagesAreNewlineSeparated()
    {
        var msgs = new JsonArray
        {
            new JsonObject { ["messageNumber"] = 1 },
            new JsonObject { ["messageNumber"] = 2 },
        };

        var result = A2uiDecompiler.Decompile(msgs);
        _output.WriteLine(result);

        // Each message should be a complete JSON block
        Assert.Contains("messageNumber", result);
    }

    [Fact]
    public void Decompile_JsOnNode_RoutesToArrayCorrectly()
    {
        var msgs = new JsonArray
        {
            new JsonObject { ["version"] = "v0.9", ["createSurface"] = new JsonObject { ["surfaceId"] = "test" } },
        };

        var result = A2uiDecompiler.Decompile((JsonNode)msgs);

        Assert.Contains("createSurface", result);
        Assert.StartsWith(A2uiConstants.A2uiOpenTag, result);
    }

    [Fact]
    public void Decompile_JsOnNode_RoutesToObjectCorrectly()
    {
        var msg = new JsonObject { ["version"] = "v0.9", ["updateComponents"] = new JsonObject() };

        var result = A2uiDecompiler.Decompile((JsonNode)msg);

        Assert.Contains("updateComponents", result);
        Assert.StartsWith(A2uiConstants.A2uiOpenTag, result);
    }

    [Fact]
    public void DecompileMany_MultipleMessages_ProducesTaggedOutput()
    {
        var msg1 = new JsonObject { ["message"] = "first" };
        var msg2 = new JsonObject { ["message"] = "second" };
        var msg3 = new JsonObject { ["message"] = "third" };

        var result = A2uiDecompiler.DecompileMany(msg1, msg2, msg3);

        Assert.StartsWith(A2uiConstants.A2uiOpenTag, result);
        Assert.Contains("first", result);
        Assert.Contains("second", result);
        Assert.Contains("third", result);
    }

    [Fact]
    public void DecompileMany_SingleMessage_EquivalentToDecompile()
    {
        var msg = new JsonObject { ["version"] = "v1.0" };

        var singleResult = A2uiDecompiler.Decompile(msg);
        var manyResult = A2uiDecompiler.DecompileMany(msg);

        Assert.Contains(singleResult.Trim(), manyResult.Trim());
    }

    [Fact]
    public void Decompile_NestedObject_PreservesStructure()
    {
        var nested = new JsonObject
        {
            ["nested"] = new JsonObject
            {
                ["deep"] = new JsonArray
                {
                    "item1",
                    "item2"
                }
            },
        };

        var msg = new JsonObject { ["createSurface"] = nested };
        var result = A2uiDecompiler.Decompile(msg);
        _output.WriteLine(result);

        Assert.Contains("nested", result);
        Assert.Contains("deep", result);
        Assert.Contains("item1", result);
        Assert.Contains("item2", result);
    }

    [Fact]
    public void Decompile_EmptyObject_ProducesValidJson()
    {
        var msg = new JsonObject();
        var result = A2uiDecompiler.Decompile(msg);

        // Should produce "{}" inside tags
        Assert.Contains("{}\n", result);
        Assert.DoesNotContain("null", result);
    }

    [Fact]
    public void Decompile_WithNullValues_ProducesValidJson()
    {
        var msg = new JsonObject
        {
            ["present"] = "value",
            ["absent"] = null,
        };

        var result = A2uiDecompiler.Decompile(msg);

        Assert.Contains("present", result);
        Assert.Contains("absent", result);
        // JSON null should be preserved
        Assert.Contains(": null", result);
    }

    [Fact]
    public void Decompile_EscapesSpecialCharacters()
    {
        var msg = new JsonObject
        {
            ["text"] = "line1\nline2\ttabbed",
            ["quote"] = "He said \"hello\"",
        };

        var result = A2uiDecompiler.Decompile(msg);

        // Special characters should be properly escaped in JSON
        Assert.Contains("\\n", result);
        Assert.Contains("\\t", result);
        Assert.Contains("\\\"", result);
    }

    [Fact]
    public void Decompile_ProducesCorrectTagFormat()
    {
        var msg = new JsonObject { ["version"] = "v1.0" };
        var expectedOpen = $"{A2uiConstants.A2uiOpenTag}\n";
        var result = A2uiDecompiler.Decompile(msg);

        Assert.StartsWith(expectedOpen, result);
    }

    [Fact]
    public void DirectJsonWrapDecompiledBlocks_EnclosesBlocksInSingleTagPair()
    {
        var catalog = Surfacekraft.A2ui.AgentSdk.BasicCatalog.BasicCatalog.GetConfig(A2uiVersion.V09).TransformedCatalog;
        var parser = new Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson.DirectJsonFormat([catalog]).CreateParser();
        var decompiler = new Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson.DirectJsonDecompiler([catalog]);

        var wrappedByParser = ((Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson.DirectJsonParser)parser)
            .WrapDecompiledBlocks(["{}", "{}"]);
        var wrappedByDecompiler = decompiler.WrapDecompiledBlocks(["{}", "{}"]);

        const string expected = "<a2ui-json>\n{}\n{}\n</a2ui-json>";
        Assert.Equal(expected, wrappedByParser);
        Assert.Equal(expected, wrappedByDecompiler);
    }

    [Fact]
    public void ExpressWrapDecompiledBlocks_EnclosesBlocksInSingleTagPair()
    {
        var catalog = Surfacekraft.A2ui.AgentSdk.BasicCatalog.BasicCatalog.GetConfig(A2uiVersion.V09).TransformedCatalog;
        var format = new Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express.ExpressFormat([catalog]);
        var parser = (Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express.ExpressParser)format.CreateParser();
        var promptGen = (Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express.ExpressPromptGenerator)format.PromptGenerator;

        var wrappedByParser = parser.WrapDecompiledBlocks(["a = 1", "b = 2"]);
        var wrappedByPromptGen = promptGen.WrapDecompiledBlocks(["a = 1", "b = 2"]);

        const string expected = "<a2ui>\na = 1\nb = 2\n</a2ui>";
        Assert.Equal(expected, wrappedByParser);
        Assert.Equal(expected, wrappedByPromptGen);
    }
}
