// Copyright (c) Surfacekraft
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

using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Diagnostics;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Surfacekraft.A2ui.AgentSdk.Processor;

/// <summary>
/// Application-scoped generator that holds registered catalog configurations and creates
/// per-request <see cref="A2uiRequestProcessor"/> instances via capability negotiation.
/// </summary>
public sealed class A2uiGenerator
{
    private readonly IReadOnlyList<CatalogConfig> _catalogs;
    private readonly IReadOnlyList<IReadOnlyList<JsonObject>>? _examples;
    private readonly InferenceFormatFactory _inferenceFormatFactory;
    private readonly bool _acceptsInlineCatalogs;
    private readonly ILoggerFactory? _loggerFactory;
    private readonly ILogger<A2uiGenerator> _logger;

    /// <summary>
    /// Initializes a new <see cref="A2uiGenerator"/> with the specified catalog configurations, optional examples,
    /// inference format factory, and inline-catalog setting.
    /// </summary>
    public A2uiGenerator(
        IEnumerable<CatalogConfig> catalogs,
        IEnumerable<IEnumerable<JsonObject>>? examples = null,
        InferenceFormatFactory? inferenceFormatFactory = null,
        bool acceptsInlineCatalogs = false,
        ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(catalogs);
        var catalogList = catalogs.ToList();
        if (catalogList.Count == 0)
        {
            throw new A2uiCatalogError("At least one catalog configuration is required.");
        }

        // Touch transformed catalogs to ensure catalog transforms succeed eagerly
        _ = catalogList.Select(c => c.TransformedCatalog).ToList();

        _catalogs = catalogList;
        _examples = examples?.Select(ex => (IReadOnlyList<JsonObject>)ex.Select(m => (JsonObject)m.DeepClone()).ToList()).ToList();
        _inferenceFormatFactory = inferenceFormatFactory ?? new ExpressFormatFactory();
        _acceptsInlineCatalogs = acceptsInlineCatalogs;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory is not null
            ? loggerFactory.CreateLogger<A2uiGenerator>()
            : NullLogger<A2uiGenerator>.Instance;
    }

    /// <summary>
    /// The registered catalog configurations.
    /// </summary>
    public IReadOnlyList<CatalogConfig> Catalogs => _catalogs;

    /// <summary>
    /// Registered few-shot examples, if any.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<JsonObject>>? Examples => _examples;

    /// <summary>
    /// Whether inline catalogs from renderer capabilities are accepted.
    /// </summary>
    public bool AcceptsInlineCatalogs => _acceptsInlineCatalogs;

    /// <summary>
    /// Negotiates active catalogs against renderer capabilities and returns a request-scoped <see cref="A2uiRequestProcessor"/>.
    /// </summary>
    public A2uiRequestProcessor CreateProcessor(
        JsonNode? rendererCapabilities = null,
        InferenceFormatFactory? inferenceFormatFactory = null,
        RendererState? state = null)
    {
        using var activity = A2uiDiagnostics.ActivitySource.StartActivity("a2ui.processor.create");
        try
        {
            if (rendererCapabilities is null)
            {
                throw new A2uiCatalogError(
                    "CreateProcessor requires renderer capabilities to negotiate against.");
            }

            var activeCatalogs = CatalogResolver.ResolveCatalogs(
                _catalogs,
                rendererCapabilities,
                _acceptsInlineCatalogs);

            if (_examples is not null)
            {
                foreach (var exampleMessages in _examples)
                {
                    try
                    {
                        RendererState.ValidatePayload(activeCatalogs, exampleMessages);
                    }
                    catch (A2uiValidationError ex)
                    {
                        throw new A2uiValidationError(
                            $"Example is invalid for the negotiated catalogs: {ex.Message}",
                            details: ex.Details,
                            code: ex.Code,
                            path: ex.Path,
                            surfaceId: ex.SurfaceId,
                            innerException: ex);
                    }
                }
            }

            var factory = inferenceFormatFactory ?? _inferenceFormatFactory;
            var processor = new A2uiRequestProcessor(activeCatalogs, _examples, factory, state, _loggerFactory);

            var formatName = A2uiDiagnostics.GetFormatName(processor.Format);
            var version = A2uiDiagnostics.GetPrimaryVersion(activeCatalogs);
            var catalogId = A2uiDiagnostics.GetPrimaryCatalogId(activeCatalogs);

            activity?.SetTag("a2ui.format", formatName);
            activity?.SetTag("a2ui.version", version);
            activity?.SetTag("a2ui.catalog.id", catalogId);
            activity?.SetTag("a2ui.catalog.count", activeCatalogs.Count);

            A2uiLogMessages.ProcessorCreated(_logger, formatName, version, catalogId, activeCatalogs.Count);
            return processor;
        }
        catch (Exception ex)
        {
            A2uiDiagnostics.RecordError(activity, ex);
            throw;
        }
    }
}
