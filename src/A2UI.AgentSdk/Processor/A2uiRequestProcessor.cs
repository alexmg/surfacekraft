// Copyright 2026 Google LLC
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//      https://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Text.Json;
using System.Text.Json.Nodes;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Exceptions;
using A2UI.AgentSdk.InferenceFormats;
using A2UI.AgentSdk.InferenceFormats.Express;
using A2UI.AgentSdk.Parser;
using A2UI.AgentSdk.Schema;
using A2UI.AgentSdk.Utils;

namespace A2UI.AgentSdk.Processor;

/// <summary>
/// A request-scoped processor bound to negotiated catalogs and an inference format.
/// </summary>
public sealed class A2uiRequestProcessor
{
    private readonly IReadOnlyList<A2uiCatalog> _activeCatalogs;
    private readonly IReadOnlyList<IReadOnlyList<JsonObject>>? _examples;
    private readonly InferenceFormat _format;
    private readonly RendererState? _state;
    private readonly Lazy<string> _promptSnippet;

    public A2uiRequestProcessor(
        IEnumerable<A2uiCatalog> activeCatalogs,
        InferenceFormat format,
        RendererState? state = null)
    {
        ArgumentNullException.ThrowIfNull(activeCatalogs);
        ArgumentNullException.ThrowIfNull(format);
        _activeCatalogs = activeCatalogs.ToList();
        _format = format;
        CheckState(state);
        _state = state;
        _promptSnippet = new Lazy<string>(() => _format.PromptGenerator.Generate());
    }

    public A2uiRequestProcessor(
        IEnumerable<A2uiCatalog> activeCatalogs,
        IReadOnlyList<IReadOnlyList<JsonObject>>? examples = null,
        InferenceFormatFactory? formatFactory = null,
        RendererState? state = null)
    {
        ArgumentNullException.ThrowIfNull(activeCatalogs);
        _activeCatalogs = activeCatalogs.ToList();
        _examples = examples;
        var factory = formatFactory ?? new ExpressFormatFactory();
        _format = factory.CreateFormat(_activeCatalogs, _examples);
        CheckState(state);
        _state = state;
        _promptSnippet = new Lazy<string>(() => _format.PromptGenerator.Generate());
    }

    /// <summary>
    /// The catalogs active for this request, in priority order.
    /// </summary>
    public IReadOnlyList<A2uiCatalog> ActiveCatalogs => _activeCatalogs;

    /// <summary>
    /// Registered examples for this processor, if any.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<JsonObject>>? Examples => _examples;

    /// <summary>
    /// The inference format bound to this request.
    /// </summary>
    public InferenceFormat Format => _format;

    /// <summary>
    /// The renderer state bound to this processor, if any.
    /// </summary>
    public RendererState? State => _state;

    /// <summary>
    /// The assembled prompt snippet describing the active catalogs in the active format.
    /// </summary>
    public string PromptSnippet => _promptSnippet.Value;

    /// <summary>
    /// Creates an empty <see cref="RendererState"/> that holds the active catalogs.
    /// </summary>
    public RendererState CreateState() => new(_activeCatalogs);

    /// <summary>
    /// Whether the processor can check responses against <paramref name="state"/>.
    /// </summary>
    public bool AcceptsState(RendererState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CatalogsKey(state.Catalogs) == CatalogsKey(_activeCatalogs);
    }

    /// <summary>
    /// Creates a new <see cref="FormatParser"/> for the active format.
    /// </summary>
    public FormatParser CreateParser() => _format.CreateParser();

    /// <summary>
    /// Parses a complete LLM response into a list of <see cref="ResponsePart"/>s.
    /// </summary>
    public IReadOnlyList<ResponsePart> ParseResponse(
        string content,
        bool wrapped = true,
        RendererState? state = null)
    {
        return _format.CreateParser().ParseResponse(content, wrapped, ResolveState(state));
    }

    /// <summary>
    /// Opens a streaming session that reads one response chunk by chunk.
    /// </summary>
    public ResponseStream OpenStream(
        bool wrapped = true,
        RendererState? state = null,
        string afterRejectedBlock = "end")
    {
        return _format.CreateParser().OpenStream(wrapped, ResolveState(state), afterRejectedBlock);
    }

    private RendererState? ResolveState(RendererState? state)
    {
        if (state is null)
        {
            return _state;
        }

        CheckState(state);
        return state;
    }

    private void CheckState(RendererState? state)
    {
        if (state is null || AcceptsState(state))
        {
            return;
        }

        throw new A2uiCatalogError(
            $"The renderer state holds catalogs [{DescribeCatalogs(state.Catalogs)}], but the processor's active catalogs are [{DescribeCatalogs(_activeCatalogs)}].");
    }

    private static string CatalogsKey(IReadOnlyList<A2uiCatalog> catalogs)
    {
        var entries = catalogs.Select(c => new[] { c.CatalogId, ToReleaseLine(c.Version) });
        return JsonSerializer.Serialize(entries);
    }

    private static string ToReleaseLine(A2uiVersion version) =>
        version switch
        {
            A2uiVersion.V08 => "v0.8",
            A2uiVersion.V09 or A2uiVersion.V091 => "v0.9",
            A2uiVersion.V10 => "1.0",
            _ => version.CanonicalValue(),
        };

    private static string DescribeCatalogs(IReadOnlyList<A2uiCatalog> catalogs) =>
        string.Join(", ", catalogs.Select(c => $"{c.CatalogId} ({c.Version.WireValue()})"));
}
