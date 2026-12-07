using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;

/// <summary>
/// Decompiles A2UI JSON protocol messages into formatted Direct JSON blocks.
/// </summary>
public sealed class DirectJsonDecompiler
{
    private static readonly JsonSerializerOptions IndentedOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly IReadOnlyList<A2uiCatalog>? _catalogs;

    /// <summary>
    /// Initializes a new <see cref="DirectJsonDecompiler"/>, optionally validating decompiled messages against <paramref name="catalogs"/>.
    /// </summary>
    /// <param name="catalogs">Optional catalogs used to validate protocol version compatibility and message payloads.</param>
    public DirectJsonDecompiler(IEnumerable<A2uiCatalog>? catalogs = null)
    {
        if (catalogs is not null)
        {
            _catalogs = CatalogHelpers.CheckCatalogs(catalogs);
        }
    }

    /// <summary>
    /// Serializes <paramref name="messages"/> into an indented JSON array string, optionally wrapped in <c>&lt;a2ui-json&gt;</c> tags.
    /// </summary>
    /// <param name="messages">The A2UI protocol messages to serialize.</param>
    /// <param name="includeTags"><c>true</c> to wrap the serialized JSON in <c>&lt;a2ui-json&gt;</c> and <c>&lt;/a2ui-json&gt;</c> tags.</param>
    /// <returns>The formatted Direct JSON string.</returns>
    public string Decompile(IEnumerable<JsonObject> messages, bool includeTags = false)
    {
        var dicts = MessageHelpers.ToMessageDicts(messages);
        if (dicts.Count == 0)
        {
            return "[]";
        }

        _ = MessageHelpers.ToMessageModels(dicts);
        if (_catalogs is not null)
        {
            CheckProtocolVersions(dicts, CatalogHelpers.CatalogsProtocolVersion(_catalogs));
            RendererState.ValidatePayload(dicts, _catalogs);
        }

        var arr = new JsonArray();
        foreach (var d in dicts)
        {
            arr.Add(d.DeepClone());
        }

        var jsonText = arr.ToJsonString(IndentedOptions).Replace("\r\n", "\n");
        return includeTags
            ? $"{DirectJsonBlocks.OpenTag}\n{jsonText}\n{DirectJsonBlocks.CloseTag}"
            : jsonText;
    }

    /// <summary>
    /// Wraps one or more decompiled JSON blocks in <c>&lt;a2ui-json&gt;</c> and <c>&lt;/a2ui-json&gt;</c> sentinel tags.
    /// </summary>
    /// <param name="blocks">The decompiled JSON block strings to wrap.</param>
    /// <returns>The combined tagged Direct JSON block.</returns>
    public string WrapDecompiledBlocks(IEnumerable<string> blocks) =>
        $"{DirectJsonBlocks.OpenTag}\n{string.Join("\n", blocks)}\n{DirectJsonBlocks.CloseTag}";

    private static void CheckProtocolVersions(IReadOnlyList<JsonObject> dicts, string expectedVersion)
    {
        var expectedVer = A2uiVersionExtensions.ToProtocolVersion(expectedVersion);
        for (var idx = 0; idx < dicts.Count; idx++)
        {
            var msg = dicts[idx];
            var msgVersion = msg["version"]?.GetValue<string>() ?? "v0.8";
            if (!A2uiVersionExtensions.TryToProtocolVersion(msgVersion, out var actualVer) || !IsProtocolVersionCompatible(actualVer, expectedVer))
            {
                throw new A2uiValidationError(
                    $"Message at index {idx} has protocol version '{msgVersion}', which does not match catalog protocol version '{expectedVersion}'.");
            }
        }
    }

    private static bool IsProtocolVersionCompatible(A2uiVersion actual, A2uiVersion expected) =>
        actual == expected || (expected == A2uiVersion.V091 && actual == A2uiVersion.V09);
}
