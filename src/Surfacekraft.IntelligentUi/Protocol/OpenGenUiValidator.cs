using System.Text.RegularExpressions;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Performs fast static guardrail validation against an <see cref="OpenGenUiPayload"/> to catch common
/// sandbox-contract violations (same-origin storage/fetch calls, top-level <c>await</c> in classic script
/// channels, missing HTML, or invalid heights).
/// </summary>
public static partial class OpenGenUiValidator
{
    /// <summary>Validates <paramref name="payload"/> and returns all detected issues.</summary>
    public static IReadOnlyList<OpenGenUiValidationIssue> Validate(OpenGenUiPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var issues = new List<OpenGenUiValidationIssue>();

        if (string.IsNullOrWhiteSpace(payload.Html))
        {
            issues.Add(new OpenGenUiValidationIssue(
                "OGUI001",
                "Generated widget payload has empty or missing 'html'.",
                OpenGenUiValidationSeverity.Error));
        }

        if (payload.InitialHeight is { } height &&
            (!double.IsFinite(height) ||
             height < OpenGenUiConstants.MinInitialHeight ||
             height > OpenGenUiConstants.MaxInitialHeight))
        {
            issues.Add(new OpenGenUiValidationIssue(
                "OGUI005",
                $"'initialHeight' ({height}) is outside the allowed [{OpenGenUiConstants.MinInitialHeight}, {OpenGenUiConstants.MaxInitialHeight}] px range.",
                OpenGenUiValidationSeverity.Warning));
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

        return issues;
    }

    private static void CheckForbiddenSandboxApis(
        string? source,
        string channel,
        List<OpenGenUiValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return;
        }

        if (ForbiddenStorageRegex().IsMatch(source))
        {
            issues.Add(new OpenGenUiValidationIssue(
                "OGUI002",
                $"Channel '{channel}' references same-origin browser storage or cookies (localStorage/sessionStorage/document.cookie/indexedDB), which are blocked in the sandbox.",
                OpenGenUiValidationSeverity.Error));
        }

        if (SameOriginFetchRegex().IsMatch(source))
        {
            issues.Add(new OpenGenUiValidationIssue(
                "OGUI003",
                $"Channel '{channel}' invokes fetch/XMLHttpRequest with a relative same-origin path; use Websandbox.connection.remote.* instead.",
                OpenGenUiValidationSeverity.Error));
        }
    }

    private static void CheckClassicScriptConstraints(
        string? source,
        string channel,
        List<OpenGenUiValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return;
        }

        if (HasTopLevelAwait(source))
        {
            issues.Add(new OpenGenUiValidationIssue(
                "OGUI004",
                $"Channel '{channel}' uses top-level 'await', which is invalid because jsFunctions and jsExpressions execute as classic scripts. Wrap async imports inside an async function.",
                OpenGenUiValidationSeverity.Error));
        }

        if (DomReadyListenerRegex().IsMatch(source))
        {
            issues.Add(new OpenGenUiValidationIssue(
                "OGUI006",
                $"Channel '{channel}' waits for DOMContentLoaded or window.onload, which may already have fired when jsFunctions/jsExpressions execute.",
                OpenGenUiValidationSeverity.Warning));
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
}
