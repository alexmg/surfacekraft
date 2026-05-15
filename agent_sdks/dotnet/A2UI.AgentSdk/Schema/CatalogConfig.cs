using System.Text.Json.Nodes;

namespace A2UI.AgentSdk.Schema;

public sealed record CatalogConfig(string Name, IA2uiCatalogProvider Provider, string? ExamplesPath = null)
{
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
