using ModelContextProtocol.Extensions.Apps;

namespace Surfacekraft.McpApps;

/// <summary>
/// Builds strict Content Security Policies and validates iframe permissions, URLs, and dimensions
/// for sandboxed MCP App resources.
/// </summary>
public static class McpAppCspBuilder
{
    private static readonly HashSet<string> SupportedIframePermissions = new(StringComparer.OrdinalIgnoreCase)
    {
        "camera",
        "microphone",
        "geolocation",
        "clipboard-read",
        "clipboard-write",
    };

    /// <summary>
    /// Builds a strict Content-Security-Policy string and sanitized iframe permission list from
    /// <paramref name="metadata"/>, stripping wildcards, malformed origins, and unsupported permissions.
    /// </summary>
    public static McpAppCspBuildResult Build(
        McpAppResourceMetadata? metadata,
        bool allowLoopbackHttp = false)
    {
        var issues = new List<McpAppValidationIssue>();
        var csp = metadata?.Csp;

        var connectOrigins = SanitizeOrigins(csp?.ConnectDomains, "connectDomains", allowLoopbackHttp, issues);
        var resourceOrigins = SanitizeOrigins(csp?.ResourceDomains, "resourceDomains", allowLoopbackHttp, issues);
        var frameOrigins = SanitizeOrigins(csp?.FrameDomains, "frameDomains", allowLoopbackHttp, issues);
        var baseUris = SanitizeOrigins(csp?.BaseUris, "baseUris", allowLoopbackHttp, issues);

        var scriptSrc = JoinTokens(["'unsafe-inline'", .. resourceOrigins]);
        var styleSrc = JoinTokens(["'unsafe-inline'", .. resourceOrigins]);
        var imgSrc = JoinTokens(["data:", "blob:", .. resourceOrigins]);
        var fontSrc = JoinTokens(["data:", .. resourceOrigins]);
        var connectSrc = connectOrigins.Count > 0 ? JoinTokens(connectOrigins) : "'none'";
        var frameSrc = frameOrigins.Count > 0 ? JoinTokens(frameOrigins) : "'none'";
        var baseUri = baseUris.Count > 0 ? JoinTokens(baseUris) : "'none'";

        var directives = new[]
        {
            "default-src 'none'",
            $"script-src {scriptSrc}",
            $"style-src {styleSrc}",
            $"img-src {imgSrc}",
            $"font-src {fontSrc}",
            $"connect-src {connectSrc}",
            $"frame-src {frameSrc}",
            "object-src 'none'",
            $"base-uri {baseUri}",
            "form-action 'none'",
        };

        var allowedPermissions = new List<string>();
        if (metadata?.Permissions is { Count: > 0 } requested)
        {
            foreach (var perm in requested)
            {
                var normalized = perm?.Trim().ToLowerInvariant();
                if (string.IsNullOrEmpty(normalized))
                {
                    continue;
                }

                if (SupportedIframePermissions.Contains(normalized))
                {
                    if (!allowedPermissions.Contains(normalized, StringComparer.Ordinal))
                    {
                        allowedPermissions.Add(normalized);
                    }
                }
                else
                {
                    issues.Add(new McpAppValidationIssue(
                        McpAppConstants.DiagnosticDisallowedPermission,
                        McpAppValidationSeverity.Warning,
                        $"Stripped unsupported MCP App iframe permission '{perm}'."));
                }
            }
        }

        return new McpAppCspBuildResult(string.Join("; ", directives), allowedPermissions, issues);
    }

    /// <summary>
    /// Validates an MCP App resource URI and HTML payload, returning any blocking errors.
    /// </summary>
    public static IReadOnlyList<McpAppValidationIssue> ValidateResourcePayload(string? resourceUri, string? html)
    {
        var issues = new List<McpAppValidationIssue>();
        if (!McpAppMetadataReader.IsValidUiResourceUri(resourceUri))
        {
            issues.Add(new McpAppValidationIssue(
                McpAppConstants.DiagnosticInvalidResourceUri,
                McpAppValidationSeverity.Error,
                $"MCP App resource URI '{resourceUri ?? string.Empty}' must be a valid absolute ui:// URI."));
        }

        if (string.IsNullOrWhiteSpace(html))
        {
            issues.Add(new McpAppValidationIssue(
                McpAppConstants.DiagnosticEmptyHtml,
                McpAppValidationSeverity.Error,
                "MCP App HTML resource payload must not be empty."));
        }

        return issues;
    }

    /// <summary>
    /// Validates a guest-requested <c>ui/open-link</c> URL. Only <c>https://</c> URLs are permitted by default.
    /// </summary>
    public static bool TryValidateOpenLinkUrl(
        string? rawUrl,
        bool allowHttp,
        out Uri? validatedUri,
        out McpAppValidationIssue? issue)
    {
        validatedUri = null;
        issue = null;

        if (string.IsNullOrWhiteSpace(rawUrl) ||
            !Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out var uri))
        {
            issue = new McpAppValidationIssue(
                McpAppConstants.DiagnosticDisallowedOpenLink,
                McpAppValidationSeverity.Error,
                "ui/open-link requires a valid absolute URL.");
            return false;
        }

        var isHttps = string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
        var isAllowedHttp = allowHttp && string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase);
        if (!isHttps && !isAllowedHttp)
        {
            issue = new McpAppValidationIssue(
                McpAppConstants.DiagnosticDisallowedOpenLink,
                McpAppValidationSeverity.Error,
                $"ui/open-link rejected URL scheme '{uri.Scheme}'. Only HTTPS links are allowed.");
            return false;
        }

        validatedUri = uri;
        return true;
    }

    /// <summary>Clamps a guest-reported iframe height to the safe bounds [<see cref="McpAppConstants.MinHeightPx"/>, <see cref="McpAppConstants.MaxHeightPx"/>].</summary>
    public static int ClampHeight(double height)
    {
        if (!double.IsFinite(height))
        {
            return McpAppConstants.MinHeightPx;
        }

        var rounded = (int)Math.Ceiling(height);
        return Math.Clamp(rounded, McpAppConstants.MinHeightPx, McpAppConstants.MaxHeightPx);
    }

    private static List<string> SanitizeOrigins(
        IList<string>? rawOrigins,
        string fieldName,
        bool allowLoopbackHttp,
        List<McpAppValidationIssue> issues)
    {
        var result = new List<string>();
        if (rawOrigins is null || rawOrigins.Count == 0)
        {
            return result;
        }

        foreach (var raw in rawOrigins)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var trimmed = raw.Trim();
            if (trimmed.Contains('*', StringComparison.Ordinal) ||
                trimmed.Contains(';', StringComparison.Ordinal) ||
                trimmed.Any(char.IsWhiteSpace) ||
                !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
            {
                issues.Add(new McpAppValidationIssue(
                    McpAppConstants.DiagnosticInvalidCspOrigin,
                    McpAppValidationSeverity.Warning,
                    $"Stripped invalid CSP origin '{raw}' from {fieldName}."));
                continue;
            }

            var isHttps = string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
            var isWss = string.Equals(uri.Scheme, "wss", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(fieldName, "connectDomains", StringComparison.Ordinal);
            var isLoopbackHttp = allowLoopbackHttp &&
                                 (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
                                  (string.Equals(uri.Scheme, "ws", StringComparison.OrdinalIgnoreCase) &&
                                   string.Equals(fieldName, "connectDomains", StringComparison.Ordinal))) &&
                                 uri.IsLoopback;

            if (!isHttps && !isWss && !isLoopbackHttp)
            {
                issues.Add(new McpAppValidationIssue(
                    McpAppConstants.DiagnosticInvalidCspOrigin,
                    McpAppValidationSeverity.Warning,
                    $"Stripped non-HTTPS CSP origin '{raw}' from {fieldName}."));
                continue;
            }

            var normalizedOrigin = uri.IsDefaultPort
                ? $"{uri.Scheme.ToLowerInvariant()}://{uri.IdnHost.ToLowerInvariant()}"
                : $"{uri.Scheme.ToLowerInvariant()}://{uri.IdnHost.ToLowerInvariant()}:{uri.Port}";

            if (!result.Contains(normalizedOrigin, StringComparer.Ordinal))
            {
                result.Add(normalizedOrigin);
            }
        }

        return result;
    }

    private static string JoinTokens(IEnumerable<string> tokens) => string.Join(' ', tokens);
}
