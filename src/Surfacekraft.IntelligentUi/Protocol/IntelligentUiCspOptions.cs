namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Server-side Content Security Policy and ES importmap configuration for Open Intelligent UI sandboxes.
/// Controls both the compiled CSP/importmap metadata emitted on <c>open-generative-ui</c> snapshots and
/// the origin allowlist validated by <see cref="IntelligentUiValidator"/> rule <c>IUI007</c>.
/// </summary>
public sealed class IntelligentUiCspOptions
{
    /// <summary>Gets the approved external origins for <c>script-src</c>.</summary>
    public IList<string> ScriptOrigins { get; } =
    [
        "https://cdnjs.cloudflare.com",
        "https://esm.sh",
        "https://cdn.jsdelivr.net",
        "https://unpkg.com",
    ];

    /// <summary>Gets the approved external origins for <c>style-src</c>.</summary>
    public IList<string> StyleOrigins { get; } =
    [
        "https://cdnjs.cloudflare.com",
        "https://cdn.jsdelivr.net",
        "https://unpkg.com",
    ];

    /// <summary>Gets the approved external origins for <c>img-src</c>.</summary>
    public IList<string> ImageOrigins { get; } =
    [
        "https://basemap.nationalmap.gov",
        "https://upload.wikimedia.org",
        "https://thumb.wikimedia.org",
    ];

    /// <summary>Gets the approved external origins for <c>font-src</c>.</summary>
    public IList<string> FontOrigins { get; } =
    [
        "https://cdnjs.cloudflare.com",
        "https://cdn.jsdelivr.net",
    ];

    /// <summary>Gets the approved external origins for <c>connect-src</c>.</summary>
    public IList<string> ConnectOrigins { get; } =
    [
        "https://cdnjs.cloudflare.com",
        "https://esm.sh",
        "https://cdn.jsdelivr.net",
        "https://unpkg.com",
    ];

    /// <summary>Gets the curated ES importmap specifier-to-URL pins injected into sandbox iframes.</summary>
    public IDictionary<string, string> ImportMap { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["three"] = "https://esm.sh/three@0.172.0",
        ["three/addons/"] = "https://esm.sh/three@0.172.0/examples/jsm/",
        ["gsap"] = "https://esm.sh/gsap@3.12.7",
        ["d3"] = "https://esm.sh/d3@7.9.0",
        ["chart.js"] = "https://esm.sh/chart.js@4.4.8",
        ["chart.js/auto"] = "https://esm.sh/chart.js@4.4.8/auto",
    };

    /// <summary>
    /// When <see langword="true"/>, <c>IUI007</c> findings for unapproved external CDN/fetch origins are reported as
    /// <see cref="IntelligentUiValidationSeverity.Error"/> instead of <see cref="IntelligentUiValidationSeverity.Warning"/>.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool TreatUnapprovedOriginsAsError { get; set; }

    /// <summary>
    /// When <see langword="true"/>, compiled CSP and importmap policy metadata is emitted on
    /// <c>open-generative-ui</c> <c>ACTIVITY_SNAPSHOT</c> payloads. Defaults to <see langword="true"/>.
    /// </summary>
    public bool EmitPolicyMetadataOnSnapshot { get; set; } = true;

    /// <summary>Returns <see langword="true"/> when <paramref name="url"/> resolves to an allowed origin for <paramref name="category"/>.</summary>
    public bool IsUrlAllowed(string url, string category)
    {
        if (!TryExtractOrigin(url, out var origin))
        {
            return false;
        }

        IList<string> allowlist = category switch
        {
            "script" => ScriptOrigins,
            "style" => StyleOrigins,
            "img" => ImageOrigins,
            "font" => FontOrigins,
            "connect" => ConnectOrigins,
            _ => ScriptOrigins,
        };

        foreach (var allowed in allowlist)
        {
            if (TryExtractOrigin(allowed, out var normalized) &&
                string.Equals(origin, normalized, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Normalizes an absolute HTTP(S) URL to its canonical <c>scheme://host[:port]</c> origin.</summary>
    public static bool TryExtractOrigin(string? url, out string origin)
    {
        origin = string.Empty;
        if (string.IsNullOrWhiteSpace(url) ||
            !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        origin = uri.IsDefaultPort
            ? $"{uri.Scheme.ToLowerInvariant()}://{uri.Host.ToLowerInvariant()}"
            : $"{uri.Scheme.ToLowerInvariant()}://{uri.Host.ToLowerInvariant()}:{uri.Port}";
        return true;
    }

    internal IntelligentUiCspOptions Clone()
    {
        var copy = new IntelligentUiCspOptions
        {
            TreatUnapprovedOriginsAsError = TreatUnapprovedOriginsAsError,
            EmitPolicyMetadataOnSnapshot = EmitPolicyMetadataOnSnapshot,
        };
        copy.ScriptOrigins.Clear();
        foreach (var o in ScriptOrigins) copy.ScriptOrigins.Add(o);
        copy.StyleOrigins.Clear();
        foreach (var o in StyleOrigins) copy.StyleOrigins.Add(o);
        copy.ImageOrigins.Clear();
        foreach (var o in ImageOrigins) copy.ImageOrigins.Add(o);
        copy.FontOrigins.Clear();
        foreach (var o in FontOrigins) copy.FontOrigins.Add(o);
        copy.ConnectOrigins.Clear();
        foreach (var o in ConnectOrigins) copy.ConnectOrigins.Add(o);
        copy.ImportMap.Clear();
        foreach (var (k, v) in ImportMap) copy.ImportMap[k] = v;
        return copy;
    }
}
