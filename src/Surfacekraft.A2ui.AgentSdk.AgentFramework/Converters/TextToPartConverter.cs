using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.A2a;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.AgentFramework;

/// <summary>
/// Converts agent response text or streaming text chunks into <see cref="A2uiDataPart"/> instances.
/// </summary>
public sealed class TextToPartConverter
{
    private readonly A2uiVersion? _version;
    private readonly A2uiStreamParser _streamParser;

    /// <summary>Initializes a new <see cref="TextToPartConverter"/> optionally bound to <paramref name="catalog"/> and <paramref name="version"/>.</summary>
    public TextToPartConverter(A2uiCatalog? catalog = null, A2uiVersion? version = null)
    {
        _version = version ?? catalog?.Version;
        _streamParser = A2uiStreamParser.Create(catalog);
    }

    /// <summary>Parses a complete response string and converts any embedded A2UI messages into data parts.</summary>
    public IReadOnlyList<A2uiDataPart> ConvertText(string content, A2uiValidator? validator = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        var responseParts = A2uiResponseParser.ParseResponseToParts(content, validator);
        return ConvertResponseParts(responseParts);
    }

    /// <summary>Feeds a streaming text chunk to the parser and returns any newly completed A2UI data parts.</summary>
    public IReadOnlyList<A2uiDataPart> ProcessChunk(string chunk)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        var responseParts = _streamParser.ProcessChunk(chunk);
        return ConvertResponseParts(responseParts);
    }

    private IReadOnlyList<A2uiDataPart> ConvertResponseParts(IReadOnlyList<ResponsePart> responseParts)
    {
        var output = new List<A2uiDataPart>();
        foreach (var part in responseParts)
        {
            if (part.A2uiJson is not { Count: > 0 } payload)
            {
                continue;
            }

            foreach (var message in payload.OfType<JsonObject>())
            {
                output.Add(A2uiA2a.CreateA2uiPart(message, _version));
            }
        }

        return output;
    }
}
