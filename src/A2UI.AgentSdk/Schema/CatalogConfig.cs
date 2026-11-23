using A2UI.AgentSdk.CatalogTransformers;

namespace A2UI.AgentSdk.Schema;

public sealed record CatalogConfig
{
    private A2uiCatalog? _catalog;
    private A2uiCatalog? _transformedCatalog;

    public CatalogConfig(
        A2uiCatalog catalog,
        IReadOnlyList<CatalogTransformer>? transformers = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalog = catalog;
        Transformers = transformers?.ToList();
        Name = catalog.CatalogId;
        Provider = new InMemoryCatalogProvider(catalog.ToJson(), catalog.ProtocolVersion, catalog.CatalogId);
    }

    public CatalogConfig(
        string name,
        IA2uiCatalogProvider provider,
        string? examplesPath = null)
    {
        Name = name;
        Provider = provider;
        ExamplesPath = examplesPath;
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

            var current = Catalog;
            if (Transformers is { Count: > 0 })
            {
                foreach (var transformer in Transformers)
                {
                    current = transformer.Transform(current);
                }
            }

            _transformedCatalog = current;
            return current;
        }
    }

    public static CatalogConfig FromPath(
        string catalogPath,
        IReadOnlyList<CatalogTransformer>? transformers = null,
        string? protocolVersion = null,
        string? catalogId = null)
    {
        var catalog = new FileSystemCatalogProvider(
            catalogPath,
            protocolVersion: protocolVersion,
            catalogId: catalogId).Load();
        return new CatalogConfig(catalog, transformers);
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
