using System.Text.RegularExpressions;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Performs fast static guardrail validation against an <see cref="IntelligentUiPayload"/> to catch common
/// sandbox-contract violations (same-origin storage/fetch calls, top-level <c>await</c> in classic script
/// channels, missing HTML, or invalid heights).
/// </summary>
public static partial class IntelligentUiValidator
{
    /// <summary>Validates <paramref name="payload"/> against default sandbox guardrails and CSP allowlists.</summary>
    public static IReadOnlyList<IntelligentUiValidationIssue> Validate(IntelligentUiPayload payload) =>
        Validate(payload, cspOptions: null);

    /// <summary>Validates <paramref name="payload"/> using <paramref name="cspOptions"/> for <c>IUI007</c> CDN/origin allowlist checks.</summary>
    public static IReadOnlyList<IntelligentUiValidationIssue> Validate(
        IntelligentUiPayload payload,
        IntelligentUiCspOptions? cspOptions)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var issues = new List<IntelligentUiValidationIssue>();
        var effectiveCsp = cspOptions ?? new IntelligentUiCspOptions();

        if (string.IsNullOrWhiteSpace(payload.Html))
        {
            issues.Add(new IntelligentUiValidationIssue(
                "IUI001",
                "Generated widget payload has empty or missing 'html'.",
                IntelligentUiValidationSeverity.Error));
        }

        if (payload.InitialHeight is { } height &&
            (!double.IsFinite(height) ||
             height < IntelligentUiConstants.MinInitialHeight ||
             height > IntelligentUiConstants.MaxInitialHeight))
        {
            issues.Add(new IntelligentUiValidationIssue(
                "IUI005",
                $"'initialHeight' ({height}) is outside the allowed [{IntelligentUiConstants.MinInitialHeight}, {IntelligentUiConstants.MaxInitialHeight}] px range.",
                IntelligentUiValidationSeverity.Warning));
        }

        CheckForbiddenSandboxApis(payload.Html, "html", issues);
        CheckForbiddenSandboxApis(payload.JsFunctions, "jsFunctions", issues);
        if (payload.JsExpressions is { Count: > 0 } expressions)
        {
            for (var i = 0; i < expressions.Count; i++)
            {
                CheckForbiddenSandboxApis(expressions[i], $"jsExpressions[{i}]", issues);
            }
        }

        CheckClassicScriptConstraints(payload.JsFunctions, "jsFunctions", issues);
        if (payload.JsExpressions is { Count: > 0 } jsExpressions)
        {
            for (var i = 0; i < jsExpressions.Count; i++)
            {
                CheckClassicScriptConstraints(jsExpressions[i], $"jsExpressions[{i}]", issues);
            }
        }

        CheckExternalOrigins(payload, effectiveCsp, issues);

        return issues;
    }

    private static void CheckExternalOrigins(
        IntelligentUiPayload payload,
        IntelligentUiCspOptions cspOptions,
        List<IntelligentUiValidationIssue> issues)
    {
        var severity = cspOptions.TreatUnapprovedOriginsAsError
            ? IntelligentUiValidationSeverity.Error
            : IntelligentUiValidationSeverity.Warning;
        var reported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(payload.Html))
        {
            foreach (Match match in HtmlScriptSrcRegex().Matches(payload.Html))
            {
                ReportIfUnapproved(match.Groups["url"].Value, "script", "html", cspOptions, severity, reported, issues);
            }

            foreach (Match match in HtmlLinkHrefRegex().Matches(payload.Html))
            {
                ReportIfUnapproved(match.Groups["url"].Value, "style", "html", cspOptions, severity, reported, issues);
            }

            CheckScriptUrls(payload.Html, "html", cspOptions, severity, reported, issues);
        }

        CheckScriptUrls(payload.JsFunctions, "jsFunctions", cspOptions, severity, reported, issues);
        if (payload.JsExpressions is { Count: > 0 } jsExpressions)
        {
            for (var i = 0; i < jsExpressions.Count; i++)
            {
                CheckScriptUrls(jsExpressions[i], $"jsExpressions[{i}]", cspOptions, severity, reported, issues);
            }
        }
    }

    private static void CheckScriptUrls(
        string? source,
        string channel,
        IntelligentUiCspOptions cspOptions,
        IntelligentUiValidationSeverity severity,
        HashSet<string> reported,
        List<IntelligentUiValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return;
        }

        foreach (Match match in DynamicImportUrlRegex().Matches(source))
        {
            ReportIfUnapproved(match.Groups["url"].Value, "script", channel, cspOptions, severity, reported, issues);
        }

        foreach (Match match in ExternalFetchUrlRegex().Matches(source))
        {
            ReportIfUnapproved(match.Groups["url"].Value, "connect", channel, cspOptions, severity, reported, issues);
        }
    }

    private static void ReportIfUnapproved(
        string url,
        string category,
        string channel,
        IntelligentUiCspOptions cspOptions,
        IntelligentUiValidationSeverity severity,
        HashSet<string> reported,
        List<IntelligentUiValidationIssue> issues)
    {
        if (cspOptions.IsUrlAllowed(url, category))
        {
            return;
        }

        var originLabel = IntelligentUiCspOptions.TryExtractOrigin(url, out var origin) ? origin : url;
        var dedupKey = $"{channel}|{category}|{originLabel}";
        if (!reported.Add(dedupKey))
        {
            return;
        }

        issues.Add(new IntelligentUiValidationIssue(
            "IUI007",
            $"Channel '{channel}' references external {category} origin '{originLabel}', which is outside the approved Intelligent UI CSP allowlist.",
            severity));
    }

    private static void CheckForbiddenSandboxApis(
        string? source,
        string channel,
        List<IntelligentUiValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return;
        }

        if (ForbiddenStorageRegex().IsMatch(source))
        {
            issues.Add(new IntelligentUiValidationIssue(
                "IUI002",
                $"Channel '{channel}' references same-origin browser storage or cookies (localStorage/sessionStorage/document.cookie/indexedDB), which are blocked in the sandbox.",
                IntelligentUiValidationSeverity.Error));
        }

        if (SameOriginFetchRegex().IsMatch(source))
        {
            issues.Add(new IntelligentUiValidationIssue(
                "IUI003",
                $"Channel '{channel}' invokes fetch/XMLHttpRequest with a relative same-origin path; use Websandbox.connection.remote.* instead.",
                IntelligentUiValidationSeverity.Error));
        }
    }

    private static void CheckClassicScriptConstraints(
        string? source,
        string channel,
        List<IntelligentUiValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return;
        }

        if (HasTopLevelAwait(source))
        {
            issues.Add(new IntelligentUiValidationIssue(
                "IUI004",
                $"Channel '{channel}' uses top-level 'await', which is invalid because jsFunctions and jsExpressions execute as classic scripts. Wrap async imports inside an async function.",
                IntelligentUiValidationSeverity.Error));
        }

        if (DomReadyListenerRegex().IsMatch(source))
        {
            issues.Add(new IntelligentUiValidationIssue(
                "IUI006",
                $"Channel '{channel}' waits for DOMContentLoaded or window.onload, which may already have fired when jsFunctions/jsExpressions execute.",
                IntelligentUiValidationSeverity.Warning));
        }
    }

    /// <summary>
    /// Lightweight brace-depth heuristic detecting top-level <c>await</c> outside any function/block body.
    /// </summary>
    private static bool HasTopLevelAwait(string script)
    {
        var braceDepth = 0;
        var inSingleQuote = false;
        var inDoubleQuote = false;
        var inTemplate = false;
        var inLineComment = false;
        var inBlockComment = false;

        for (var i = 0; i < script.Length; i++)
        {
            var c = script[i];
            var next = i + 1 < script.Length ? script[i + 1] : '\0';

            if (inLineComment)
            {
                if (c == '\n') inLineComment = false;
                continue;
            }

            if (inBlockComment)
            {
                if (c == '*' && next == '/')
                {
                    inBlockComment = false;
                    i++;
                }

                continue;
            }

            if (inSingleQuote)
            {
                if (c == '\\') i++;
                else if (c == '\'') inSingleQuote = false;
                continue;
            }

            if (inDoubleQuote)
            {
                if (c == '\\') i++;
                else if (c == '"') inDoubleQuote = false;
                continue;
            }

            if (inTemplate)
            {
                if (c == '\\') i++;
                else if (c == '`') inTemplate = false;
                continue;
            }

            if (c == '/' && next == '/')
            {
                inLineComment = true;
                i++;
                continue;
            }

            if (c == '/' && next == '*')
            {
                inBlockComment = true;
                i++;
                continue;
            }

            if (c == '\'') { inSingleQuote = true; continue; }
            if (c == '"') { inDoubleQuote = true; continue; }
            if (c == '`') { inTemplate = true; continue; }

            if (c == '{') { braceDepth++; continue; }
            if (c == '}') { if (braceDepth > 0) braceDepth--; continue; }

            if (braceDepth == 0 &&
                c == 'a' &&
                i + 5 <= script.Length &&
                script.AsSpan(i, 5).SequenceEqual("await") &&
                (i == 0 || !IsIdentifierChar(script[i - 1])) &&
                (i + 5 == script.Length || !IsIdentifierChar(script[i + 5])))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsIdentifierChar(char c) => char.IsLetterOrDigit(c) || c == '_' || c == '$';

    [GeneratedRegex(@"\b(localStorage|sessionStorage|indexedDB)\b|document\s*\.\s*cookie\b", RegexOptions.CultureInvariant)]
    private static partial Regex ForbiddenStorageRegex();

    [GeneratedRegex(@"\bfetch\s*\(\s*['""`]\s*/(?!/)", RegexOptions.CultureInvariant)]
    private static partial Regex SameOriginFetchRegex();

    [GeneratedRegex(@"\bDOMContentLoaded\b|window\s*\.\s*onload\b", RegexOptions.CultureInvariant)]
    private static partial Regex DomReadyListenerRegex();

    [GeneratedRegex(@"<script\b[^>]*\bsrc\s*=\s*['""](?<url>https?://[^'""\s>]+)['""]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HtmlScriptSrcRegex();

    [GeneratedRegex(@"<link\b[^>]*\bhref\s*=\s*['""](?<url>https?://[^'""\s>]+)['""]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HtmlLinkHrefRegex();

    [GeneratedRegex(@"(?:\bimport\s*\(\s*|\bfrom\s*)['""`](?<url>https?://[^'""`\s)]+)['""`]", RegexOptions.CultureInvariant)]
    private static partial Regex DynamicImportUrlRegex();

    [GeneratedRegex(@"\bfetch\s*\(\s*['""`](?<url>https?://[^'""`\s)]+)['""`]", RegexOptions.CultureInvariant)]
    private static partial Regex ExternalFetchUrlRegex();
}
