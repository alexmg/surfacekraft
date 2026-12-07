using System.Text;
using Microsoft.CodeAnalysis.CSharp;

namespace Surfacekraft.A2ui.SourceGenerator.Emission;

internal static class CSharpIdentifierHelper
{
    public static string ToPascalCase(string raw, string fallback = "Value")
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        var tokens = SplitTokens(raw);
        if (tokens.Count == 0)
        {
            return fallback;
        }

        var sb = new StringBuilder();
        foreach (var token in tokens)
        {
            if (token.Length == 0)
            {
                continue;
            }

            if (IsAllUpperAcronym(token) && token.Length > 1)
            {
                sb.Append(char.ToUpperInvariant(token[0]));
                for (var i = 1; i < token.Length; i++)
                {
                    sb.Append(char.ToLowerInvariant(token[i]));
                }
            }
            else
            {
                sb.Append(char.ToUpperInvariant(token[0]));
                if (token.Length > 1)
                {
                    sb.Append(token, 1, token.Length - 1);
                }
            }
        }

        var candidate = sb.ToString();
        if (candidate.Length == 0)
        {
            return fallback;
        }

        if (!IsValidStartChar(candidate[0]))
        {
            candidate = "_" + candidate;
        }

        return candidate;
    }

    public static string ToCamelCase(string raw, string fallback = "value")
    {
        var pascal = ToPascalCase(raw, fallback);
        if (pascal.Length == 0)
        {
            return fallback;
        }

        string camel;
        if (pascal[0] == '_')
        {
            camel = pascal;
        }
        else
        {
            camel = char.ToLowerInvariant(pascal[0]) + pascal.Substring(1);
        }

        return EscapeIfKeyword(camel);
    }

    public static string EscapeIfKeyword(string identifier)
    {
        if (string.IsNullOrEmpty(identifier))
        {
            return "_value";
        }

        var kind = SyntaxFacts.GetKeywordKind(identifier);
        if (kind != SyntaxKind.None)
        {
            return "@" + identifier;
        }

        return identifier;
    }

    public static string? ToSnakeCaseIfDifferent(string wireName)
    {
        if (string.IsNullOrEmpty(wireName))
        {
            return null;
        }

        var sb = new StringBuilder(wireName.Length + 4);
        for (var i = 0; i < wireName.Length; i++)
        {
            var c = wireName[i];
            if (char.IsUpper(c))
            {
                if (i > 0 && wireName[i - 1] != '_' && !char.IsUpper(wireName[i - 1]))
                {
                    sb.Append('_');
                }

                sb.Append(char.ToLowerInvariant(c));
            }
            else
            {
                sb.Append(c);
            }
        }

        var snake = sb.ToString();
        return string.Equals(snake, wireName, StringComparison.Ordinal) ? null : snake;
    }

    public static string Singularize(string pascalName)
    {
        if (string.IsNullOrEmpty(pascalName))
        {
            return "Item";
        }

        if (pascalName.Length > 3 && pascalName.EndsWith("ies", StringComparison.Ordinal))
        {
            return pascalName.Substring(0, pascalName.Length - 3) + "y";
        }

        if (pascalName.Length > 3 &&
            (pascalName.EndsWith("ses", StringComparison.Ordinal) ||
             pascalName.EndsWith("xes", StringComparison.Ordinal) ||
             pascalName.EndsWith("ches", StringComparison.Ordinal) ||
             pascalName.EndsWith("shes", StringComparison.Ordinal)))
        {
            return pascalName.Substring(0, pascalName.Length - 2);
        }

        if (pascalName.Length > 2 &&
            pascalName.EndsWith("s", StringComparison.Ordinal) &&
            !pascalName.EndsWith("ss", StringComparison.Ordinal) &&
            !pascalName.EndsWith("us", StringComparison.Ordinal) &&
            !pascalName.EndsWith("is", StringComparison.Ordinal))
        {
            return pascalName.Substring(0, pascalName.Length - 1);
        }

        return pascalName;
    }

    public static string DeriveCatalogClassName(string? explicitName, string? title, string? catalogId, string filePath)
    {
        if (!string.IsNullOrWhiteSpace(explicitName))
        {
            var trimmed = explicitName!.Trim();
            if (SyntaxFacts.IsValidIdentifier(trimmed))
            {
                return EscapeIfKeyword(trimmed);
            }

            return ToPascalCase(trimmed, "GeneratedCatalog");
        }

        if (!string.IsNullOrWhiteSpace(title))
        {
            var cleaned = title!.Trim();
            if (cleaned.StartsWith("A2UI ", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(5).Trim();
            }

            var pascal = ToPascalCase(cleaned, string.Empty);
            if (!string.IsNullOrEmpty(pascal))
            {
                if (!pascal.EndsWith("Catalog", StringComparison.Ordinal))
                {
                    pascal += "Catalog";
                }

                return pascal;
            }
        }

        if (!string.IsNullOrWhiteSpace(catalogId))
        {
            var segments = catalogId!.Split(new[] { '/', ':', '.' }, StringSplitOptions.RemoveEmptyEntries);
            for (var i = segments.Length - 1; i >= 0; i--)
            {
                var seg = segments[i];
                if (seg.Equals("json", StringComparison.OrdinalIgnoreCase) ||
                    seg.Equals("catalog", StringComparison.OrdinalIgnoreCase) ||
                    seg.StartsWith("v", StringComparison.OrdinalIgnoreCase) && seg.Length <= 4)
                {
                    continue;
                }

                var pascal = ToPascalCase(seg, string.Empty);
                if (!string.IsNullOrEmpty(pascal))
                {
                    return pascal.EndsWith("Catalog", StringComparison.Ordinal) ? pascal : pascal + "Catalog";
                }
            }
        }

        var fileName = Path.GetFileNameWithoutExtension(filePath);
        var fromFile = ToPascalCase(fileName, "GeneratedCatalog");
        return fromFile.EndsWith("Catalog", StringComparison.Ordinal) ? fromFile : fromFile + "Catalog";
    }

    public static string SanitizeNamespace(string rawNamespace)
    {
        var parts = rawNamespace.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return "Surfacekraft.A2ui.Generated";
        }

        var sanitized = new List<string>(parts.Length);
        foreach (var part in parts)
        {
            var trimmed = part.Trim();
            var clean = SyntaxFacts.IsValidIdentifier(trimmed)
                ? trimmed
                : ToPascalCase(trimmed, "Generated");
            sanitized.Add(EscapeIfKeyword(clean));
        }

        return string.Join(".", sanitized);
    }

    public static string SanitizeHintSegment(string raw)
    {
        var sb = new StringBuilder(raw.Length);
        foreach (var c in raw)
        {
            sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
        }

        return sb.Length == 0 ? "Catalog" : sb.ToString();
    }

    public static string EscapeStringLiteral(string value)
    {
        var sb = new StringBuilder(value.Length + 2);
        sb.Append('"');
        foreach (var c in value)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\r': sb.Append("\\r"); break;
                case '\n': sb.Append("\\n"); break;
                case '\t': sb.Append("\\t"); break;
                case '\0': sb.Append("\\0"); break;
                default: sb.Append(c); break;
            }
        }

        sb.Append('"');
        return sb.ToString();
    }

    public static string EscapeXmlDoc(string value)
    {
        var normalized = value.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Trim();
        var sb = new StringBuilder(normalized.Length + 16);
        foreach (var c in normalized)
        {
            switch (c)
            {
                case '&': sb.Append("&amp;"); break;
                case '<': sb.Append("&lt;"); break;
                case '>': sb.Append("&gt;"); break;
                default: sb.Append(c); break;
            }
        }

        return sb.ToString();
    }

    private static List<string> SplitTokens(string raw)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();

        for (var i = 0; i < raw.Length; i++)
        {
            var c = raw[i];
            if (!char.IsLetterOrDigit(c))
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }

                continue;
            }

            if (current.Length > 0 && char.IsUpper(c))
            {
                var prev = current[current.Length - 1];
                var nextIsLower = i + 1 < raw.Length && char.IsLower(raw[i + 1]);
                if (char.IsLower(prev) || char.IsDigit(prev) || (char.IsUpper(prev) && nextIsLower))
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }
            }

            current.Append(c);
        }

        if (current.Length > 0)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }

    private static bool IsAllUpperAcronym(string token)
    {
        var hasLetter = false;
        foreach (var c in token)
        {
            if (char.IsLetter(c))
            {
                hasLetter = true;
                if (!char.IsUpper(c))
                {
                    return false;
                }
            }
        }

        return hasLetter;
    }

    private static bool IsValidStartChar(char c) => char.IsLetter(c) || c == '_';
}
