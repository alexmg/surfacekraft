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

using System.Diagnostics;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Diagnostics;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Surfacekraft.A2ui.AgentSdk.Processor;

/// <summary>
/// A request-scoped processor bound to negotiated catalogs and an inference format.
/// </summary>
public sealed class A2uiRequestProcessor
{
    private readonly IReadOnlyList<A2uiCatalog> _activeCatalogs;
    private readonly IReadOnlyList<IReadOnlyList<JsonObject>>? _examples;
    private readonly InferenceFormat _format;
    private readonly RendererState? _state;
    private readonly ILogger<A2uiRequestProcessor> _logger;
    private readonly Lazy<string> _promptSnippet;

    /// <summary>
    /// Initializes a new <see cref="A2uiRequestProcessor"/> bound to <paramref name="activeCatalogs"/> and an explicit <paramref name="format"/>.
    /// </summary>
    public A2uiRequestProcessor(
        IEnumerable<A2uiCatalog> activeCatalogs,
        InferenceFormat format,
        RendererState? state = null,
        ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(activeCatalogs);
        ArgumentNullException.ThrowIfNull(format);
        _activeCatalogs = activeCatalogs.ToList();
        _format = format;
        CheckState(state);
        _state = state;
        _logger = loggerFactory is not null
            ? loggerFactory.CreateLogger<A2uiRequestProcessor>()
            : NullLogger<A2uiRequestProcessor>.Instance;
        _promptSnippet = new Lazy<string>(GeneratePromptSnippet);
    }

    /// <summary>
    /// Initializes a new <see cref="A2uiRequestProcessor"/> using <paramref name="formatFactory"/> (defaulting to Express).
    /// </summary>
    public A2uiRequestProcessor(
        IEnumerable<A2uiCatalog> activeCatalogs,
        IReadOnlyList<IReadOnlyList<JsonObject>>? examples = null,
        InferenceFormatFactory? formatFactory = null,
        RendererState? state = null,
        ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(activeCatalogs);
        _activeCatalogs = activeCatalogs.ToList();
        _examples = examples;
        var factory = formatFactory ?? new ExpressFormatFactory();
        _format = factory.CreateFormat(_activeCatalogs, _examples);
        CheckState(state);
        _state = state;
        _logger = loggerFactory is not null
            ? loggerFactory.CreateLogger<A2uiRequestProcessor>()
            : NullLogger<A2uiRequestProcessor>.Instance;
        _promptSnippet = new Lazy<string>(GeneratePromptSnippet);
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
        var formatName = A2uiDiagnostics.GetFormatName(_format);
        var version = A2uiDiagnostics.GetPrimaryVersion(_activeCatalogs);
        var catalogId = A2uiDiagnostics.GetPrimaryCatalogId(_activeCatalogs);

        using var activity = A2uiDiagnostics.ActivitySource.StartActivity("a2ui.parse");
        activity?.SetTag("a2ui.format", formatName);
        activity?.SetTag("a2ui.version", version);
        activity?.SetTag("a2ui.catalog.id", catalogId);
        activity?.SetTag("a2ui.wrapped", wrapped);

        var startTimestamp = Stopwatch.GetTimestamp();
        try
        {
            var parts = _format.CreateParser().ParseResponse(content, wrapped, ResolveState(state));
            var elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;

            var blockCount = 0;
            var messageCount = 0;
            foreach (var part in parts)
            {
                if (part is A2uiPart a2uiPart)
                {
                    blockCount++;
                    messageCount += a2uiPart.A2ui.Count;
                }
            }

            activity?.SetTag("a2ui.blocks.count", blockCount);
            activity?.SetTag("a2ui.messages.count", messageCount);

            A2uiDiagnostics.ParseDurationMs.Record(
                elapsedMs,
                new KeyValuePair<string, object?>("a2ui.format", formatName),
                new KeyValuePair<string, object?>("a2ui.version", version),
                new KeyValuePair<string, object?>("a2ui.result", "ok"));
            A2uiDiagnostics.ParseRequests.Add(
                1,
                new KeyValuePair<string, object?>("a2ui.format", formatName),
                new KeyValuePair<string, object?>("a2ui.version", version),
                new KeyValuePair<string, object?>("a2ui.result", "ok"));

            A2uiLogMessages.ParseCompleted(_logger, formatName, version, blockCount, messageCount, elapsedMs);
            return parts;
        }
        catch (Exception ex)
        {
            var elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
            var errorCode = A2uiDiagnostics.GetErrorCode(ex);
            A2uiDiagnostics.RecordError(activity, ex);

            A2uiDiagnostics.ParseDurationMs.Record(
                elapsedMs,
                new KeyValuePair<string, object?>("a2ui.format", formatName),
                new KeyValuePair<string, object?>("a2ui.version", version),
                new KeyValuePair<string, object?>("a2ui.result", "error"));
            A2uiDiagnostics.ParseRequests.Add(
                1,
                new KeyValuePair<string, object?>("a2ui.format", formatName),
                new KeyValuePair<string, object?>("a2ui.version", version),
                new KeyValuePair<string, object?>("a2ui.result", "error"),
                new KeyValuePair<string, object?>("a2ui.error.code", errorCode));

            A2uiLogMessages.ParseFailed(_logger, formatName, version, errorCode, elapsedMs, ex.Message);
            throw;
        }
    }

    /// <summary>
    /// Opens a streaming session that reads one response chunk by chunk.
    /// </summary>
    public ResponseStream OpenStream(
        bool wrapped = true,
        RendererState? state = null,
        string afterRejectedBlock = "end")
    {
        var inner = _format.CreateParser().OpenStream(wrapped, ResolveState(state), afterRejectedBlock);
        var formatName = A2uiDiagnostics.GetFormatName(_format);
        var version = A2uiDiagnostics.GetPrimaryVersion(_activeCatalogs);
        var catalogId = A2uiDiagnostics.GetPrimaryCatalogId(_activeCatalogs);

        return new InstrumentedResponseStream(
            inner,
            formatName,
            version,
            catalogId,
            wrapped,
            afterRejectedBlock,
            _logger);
    }

    private string GeneratePromptSnippet()
    {
        var snippet = _format.PromptGenerator.Generate();
        A2uiLogMessages.PromptSnippetGenerated(
            _logger,
            A2uiDiagnostics.GetFormatName(_format),
            A2uiDiagnostics.GetPrimaryVersion(_activeCatalogs),
            A2uiDiagnostics.GetPrimaryCatalogId(_activeCatalogs),
            snippet.Length);
        return snippet;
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
        var arr = new JsonArray();
        foreach (var c in catalogs)
        {
            arr.Add((JsonNode)new JsonArray((JsonNode)c.CatalogId, (JsonNode)ToReleaseLine(c.Version)));
        }

        return arr.ToJsonString();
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

    private sealed class InstrumentedResponseStream : ResponseStream, IDisposable
    {
        private readonly ResponseStream _inner;
        private readonly string _formatName;
        private readonly string _version;
        private readonly string _afterRejectedBlock;
        private readonly ILogger _logger;
        private readonly Activity? _activity;
        private readonly long _startTimestamp;
        private int _chunkCount;
        private int _messageCount;
        private int _rejectedBlocks;
        private bool _completed;

        public InstrumentedResponseStream(
            ResponseStream inner,
            string formatName,
            string version,
            string catalogId,
            bool wrapped,
            string afterRejectedBlock,
            ILogger logger)
        {
            _inner = inner;
            _formatName = formatName;
            _version = version;
            _afterRejectedBlock = afterRejectedBlock;
            _logger = logger;
            _startTimestamp = Stopwatch.GetTimestamp();

            _activity = A2uiDiagnostics.ActivitySource.StartActivity("a2ui.stream");
            _activity?.SetTag("a2ui.format", formatName);
            _activity?.SetTag("a2ui.version", version);
            _activity?.SetTag("a2ui.catalog.id", catalogId);
            _activity?.SetTag("a2ui.wrapped", wrapped);
            _activity?.SetTag("a2ui.stream.after_rejected_block", afterRejectedBlock);

            A2uiLogMessages.StreamOpened(_logger, formatName, version, wrapped, afterRejectedBlock);
        }

        public override RendererState? State => _inner.State;
        public override bool IsInBlock => _inner.IsInBlock;

        public override IReadOnlyList<StreamPart> Append(string chunk)
        {
            _chunkCount++;
            try
            {
                var parts = _inner.Append(chunk);
                ObserveParts(parts);
                return parts;
            }
            catch (Exception ex)
            {
                A2uiDiagnostics.RecordError(_activity, ex);
                CompleteStream(failed: true);
                throw;
            }
        }

        public override IReadOnlyList<StreamPart> FinalizeStream()
        {
            try
            {
                var parts = _inner.FinalizeStream();
                ObserveParts(parts);
                CompleteStream(failed: _rejectedBlocks > 0);
                return parts;
            }
            catch (Exception ex)
            {
                A2uiDiagnostics.RecordError(_activity, ex);
                CompleteStream(failed: true);
                throw;
            }
        }

        public void Dispose()
        {
            CompleteStream(failed: _rejectedBlocks > 0);
        }

        private void ObserveParts(IReadOnlyList<StreamPart> parts)
        {
            foreach (var part in parts)
            {
                if (part is A2uiPart a2uiPart && a2uiPart.A2ui.Count > 0)
                {
                    _messageCount += a2uiPart.A2ui.Count;
                    A2uiDiagnostics.StreamMessages.Add(
                        a2uiPart.A2ui.Count,
                        new KeyValuePair<string, object?>("a2ui.format", _formatName),
                        new KeyValuePair<string, object?>("a2ui.version", _version));
                }
                else if (part is ErrorPart errPart)
                {
                    _rejectedBlocks++;
                    var errorCode = A2uiDiagnostics.GetErrorCode(errPart.Error);
                    A2uiDiagnostics.StreamRejectedBlocks.Add(
                        1,
                        new KeyValuePair<string, object?>("a2ui.format", _formatName),
                        new KeyValuePair<string, object?>("a2ui.version", _version),
                        new KeyValuePair<string, object?>("a2ui.error.code", errorCode));
                    A2uiDiagnostics.RecordError(_activity, errPart.Error);
                    A2uiLogMessages.StreamRejectedBlock(
                        _logger,
                        _formatName,
                        _version,
                        errorCode,
                        _afterRejectedBlock,
                        errPart.Error.Message);
                }
            }
        }

        private void CompleteStream(bool failed)
        {
            if (_completed)
            {
                return;
            }

            _completed = true;
            var elapsedMs = Stopwatch.GetElapsedTime(_startTimestamp).TotalMilliseconds;

            _activity?.SetTag("a2ui.stream.chunks", _chunkCount);
            _activity?.SetTag("a2ui.stream.messages", _messageCount);
            _activity?.SetTag("a2ui.stream.rejected_blocks", _rejectedBlocks);
            _activity?.Dispose();

            A2uiDiagnostics.StreamDurationMs.Record(
                elapsedMs,
                new KeyValuePair<string, object?>("a2ui.format", _formatName),
                new KeyValuePair<string, object?>("a2ui.version", _version),
                new KeyValuePair<string, object?>("a2ui.result", failed ? "error" : "ok"));

            A2uiLogMessages.StreamClosed(
                _logger,
                _formatName,
                _version,
                _chunkCount,
                _messageCount,
                _rejectedBlocks,
                elapsedMs);
        }
    }
}
