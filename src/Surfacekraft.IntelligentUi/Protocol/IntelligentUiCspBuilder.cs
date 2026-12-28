using System.Text;
using System.Text.Json.Nodes;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Compiles strict Content Security Policy strings and ES importmap descriptors from
/// <see cref="IntelligentUiCspOptions"/> for Open Intelligent UI sandboxes.
/// </summary>
public static class IntelligentUiCspBuilder
{
    /// <summary>Builds a compiled CSP header/meta policy string from <paramref name="options"/>.</summary>
    public static string BuildPolicy(IntelligentUiCspOptions? options = null)
    {
        var opts = options ?? new IntelligentUiCspOptions();
        var sb = new StringBuilder();
        sb.Append("default-src 'none'; ");
        AppendDirective(sb, "script-src", ["'unsafe-inline'", "'unsafe-eval'"], opts.ScriptOrigins);
        AppendDirective(sb, "style-src", ["'unsafe-inline'"], opts.StyleOrigins);
        AppendDirective(sb, "img-src", ["data:", "blob:"], opts.ImageOrigins);
        AppendDirective(sb, "font-src", ["data:"], opts.FontOrigins);
        AppendDirective(sb, "connect-src", [], opts.ConnectOrigins);
        sb.Append("frame-src 'none'; object-src 'none'; base-uri 'none'; form-action 'none';");
        return sb.ToString();
    }

    /// <summary>Builds a JSON importmap object (<c>{ "imports": { ... } }</c>) from <paramref name="options"/>.</summary>
    public static JsonObject BuildImportMapJson(IntelligentUiCspOptions? options = null)
    {
        var opts = options ?? new IntelligentUiCspOptions();
        var imports = new JsonObject();
        foreach (var (specifier, target) in opts.ImportMap)
        {
            if (!string.IsNullOrWhiteSpace(specifier) && !string.IsNullOrWhiteSpace(target))
            {
                imports[specifier.Trim()] = target.Trim();
            }
        }

        return new JsonObject
        {
            ["imports"] = imports,
        };
    }

    private static void AppendDirective(
        StringBuilder sb,
        string directive,
        IReadOnlyList<string> baseTokens,
        IList<string> origins)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tokens = new List<string>(baseTokens.Count + origins.Count);
        foreach (var token in baseTokens)
        {
            if (seen.Add(token))
            {
                tokens.Add(token);
            }
        }

        foreach (var raw in origins)
        {
            if (IntelligentUiCspOptions.TryExtractOrigin(raw, out var normalized) && seen.Add(normalized))
            {
                tokens.Add(normalized);
            }
        }

        sb.Append(directive).Append(' ');
        if (tokens.Count == 0)
        {
            sb.Append("'none'");
        }
        else
        {
            sb.Append(string.Join(' ', tokens));
        }

        sb.Append("; ");
    }
}
