using System.Diagnostics;
using A2ui.AgentSdk.CatalogTransformers;
using A2ui.AgentSdk.Core;
using A2ui.AgentSdk.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace A2ui.AgentSdk.Schema;

public sealed record CatalogConfig
{
    private A2uiCatalog? _catalog;
    private A2uiCatalog? _transformedCatalog;
    private readonly ILogger<CatalogConfig> _logger;

    public CatalogConfig(
        A2uiCatalog catalog,
        IReadOnlyList<CatalogTransformer>? transformers = null,
        ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalog = catalog;
        Transformers = transformers?.ToList();
        Name = catalog.CatalogId;
        Provider = new InMemoryCatalogProvider(catalog.ToJson(), catalog.ProtocolVersion, catalog.CatalogId);
        _logger = loggerFactory is not null
            ? loggerFactory.CreateLogger<CatalogConfig>()
            : NullLogger<CatalogConfig>.Instance;
    }

    public CatalogConfig(
        string name,
        IA2uiCatalogProvider provider,
        string? examplesPath = null,
        ILoggerFactory? loggerFactory = null)
    {
        Name = name;
        Provider = provider;
        ExamplesPath = examplesPath;
        _logger = loggerFactory is not null
            ? loggerFactory.CreateLogger<CatalogConfig>()
            : NullLogger<CatalogConfig>.Instance;
    }

    public string Name { get; }
    public IA2uiCatalogProvider Provider { get; }
    public string? ExamplesPath { get; }
    public IReadOnlyList<CatalogTransformer>? Transformers { get; }

    public A2uiCatalog Catalog =>
        _catalog ??= Provider is CatalogProvider cp
            ? cp.Load()
            : A2uiCatalog.FromJson(Provider.Load(), catalogId: Name);

    public A2uiCatalog TransformedCatalog
    {
        get
        {
            if (_transformedCatalog is not null)
            {
                return _transformedCatalog;
            }

            using var activity = A2uiDiagnostics.ActivitySource.StartActivity("a2ui.catalog.load");
            try
            {
                var raw = Catalog;
                var rawComponentCount = raw.Components.Count;
                var current = raw;
                var transformerCount = Transformers?.Count ?? 0;

                if (Transformers is { Count: > 0 })
                {
                    foreach (var transformer in Transformers)
                    {
                        current = transformer.Transform(current);
                    }
                }

                var version = current.Version.WireValue();
                activity?.SetTag("a2ui.catalog.id", current.CatalogId);
                activity?.SetTag("a2ui.version", version);
                activity?.SetTag("a2ui.catalog.components_count", current.Components.Count);
                activity?.SetTag("a2ui.catalog.functions_count", current.Functions.Count);
                activity?.SetTag("a2ui.catalog.transformers_count", transformerCount);

                A2uiLogMessages.CatalogLoaded(
                    _logger,
                    current.CatalogId,
                    version,
                    current.Components.Count,
                    current.Functions.Count,
                    transformerCount,
                    rawComponentCount);

                _transformedCatalog = current;
                return current;
            }
            catch (Exception ex)
            {
                A2uiDiagnostics.RecordError(activity, ex);
                throw;
            }
        }
    }

    public static CatalogConfig FromPath(
        string catalogPath,
        IReadOnlyList<CatalogTransformer>? transformers = null,
        string? protocolVersion = null,
        string? catalogId = null,
        ILoggerFactory? loggerFactory = null)
    {
        var catalog = new FileSystemCatalogProvider(
            catalogPath,
            protocolVersion: protocolVersion,
            catalogId: catalogId).Load();
        return new CatalogConfig(catalog, transformers, loggerFactory);
    }

    public static CatalogConfig FromPath(string name, string catalogPath, string? examplesPath = null)
    {
        if (string.IsNullOrWhiteSpace(catalogPath))
        {
            throw new ArgumentException("catalogPath is required.", nameof(catalogPath));
        }

        if (Uri.TryCreate(catalogPath, UriKind.Absolute, out var uri))
        {
            if (uri.Scheme == Uri.UriSchemeFile)
            {
                return new CatalogConfig(name, new FileSystemCatalogProvider(uri.LocalPath), ResolveExamplesPath(examplesPath));
            }

            if (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            {
                throw new NotSupportedException("HTTP catalog loading is not implemented.");
            }
        }

        return new CatalogConfig(name, new FileSystemCatalogProvider(catalogPath), ResolveExamplesPath(examplesPath));
    }

    public static string? ResolveExamplesPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        if (Uri.TryCreate(path, UriKind.Absolute, out var uri))
        {
            if (uri.Scheme == Uri.UriSchemeFile)
            {
                return uri.LocalPath;
            }

            throw new ArgumentException($"Unsupported examples URL scheme: {path}", nameof(path));
        }

        return path;
    }
}
