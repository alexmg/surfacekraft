using System.Text.Json.Nodes;
using A2ui.AgentSdk.A2a;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Parser;
using A2ui.AgentSdk.Schema;

namespace A2ui.AgentSdk.AgentFramework;

public sealed class TextToPartConverter
{
    private readonly A2uiVersion? _version;
    private readonly A2uiStreamParser _streamParser;

    public TextToPartConverter(A2uiCatalog? catalog = null, A2uiVersion? version = null)
    {
        _version = version ?? catalog?.Version;
        _streamParser = A2uiStreamParser.Create(catalog);
    }

    public IReadOnlyList<A2uiDataPart> ConvertText(string content, A2uiValidator? validator = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        var responseParts = A2uiResponseParser.ParseResponseToParts(content, validator);
        return ConvertResponseParts(responseParts);
    }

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
