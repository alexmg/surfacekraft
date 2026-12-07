using Surfacekraft.A2ui.AgentSdk.CatalogTransformers;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Configuration describing how to load and optionally transform an A2UI catalog.
/// </summary>
public sealed record CatalogConfig
{
    private A2uiCatalog? _catalog;
    private A2uiCatalog? _transformedCatalog;
    private readonly ILogger<CatalogConfig> _logger;

    /// <summary>
    /// Initializes a <see cref="CatalogConfig"/> from an already-loaded <see cref="A2uiCatalog"/>.
    /// </summary>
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

    /// <summary>
    /// Initializes a <see cref="CatalogConfig"/> from a catalog name and provider.
    /// </summary>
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

    /// <summary>
    /// Gets the catalog name or identifier.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the provider used to load the raw catalog schema.
    /// </summary>
    public IA2uiCatalogProvider Provider { get; }

    /// <summary>
    /// Gets the optional filesystem path or directory containing example payloads.
    /// </summary>
    public string? ExamplesPath { get; }

    /// <summary>
    /// Gets the optional ordered list of transformers applied to the loaded catalog.
    /// </summary>
    public IReadOnlyList<CatalogTransformer>? Transformers { get; }

    /// <summary>
    /// Gets the lazily loaded, untransformed <see cref="A2uiCatalog"/>.
    /// </summary>
    public A2uiCatalog Catalog =>
        _catalog ??= Provider is CatalogProvider cp
            ? cp.Load()
            : A2uiCatalog.FromJson(Provider.Load(), catalogId: Name);

    /// <summary>
    /// Gets the catalog after applying all configured <see cref="Transformers"/>.
    /// </summary>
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

    /// <summary>
    /// Creates a <see cref="CatalogConfig"/> by loading a catalog from <paramref name="catalogPath"/>.
    /// </summary>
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

    /// <summary>
    /// Creates a named <see cref="CatalogConfig"/> backed by a filesystem catalog path and optional examples path.
    /// </summary>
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

    /// <summary>
    /// Resolves a filesystem path or <c>file://</c> URI for catalog examples into a local path.
    /// </summary>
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
