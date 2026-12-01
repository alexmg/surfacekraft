using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using A2ui.AgentSdk.Exceptions;
using A2ui.AgentSdk.Parser;

namespace A2ui.AgentSdk.InferenceFormats.DirectJson;

public static partial class DirectJsonBlocks
{
    public const string OpenTag = "<a2ui-json>";
    public const string CloseTag = "</a2ui-json>";

    public static readonly Regex OpenTagRegex = new(@"<a2ui-json(?:\s[^>]*)?>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    public static readonly Regex CloseTagRegex = new(@"</a2ui-json\s*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    public static readonly Regex OpenTagStartRegex = new(@"<a2ui-json\s[^>]*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CloseTagStartRegex = new(@"</a2ui-json\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string? CleanJsonPayload(string text, int? end = null)
    {
        var slice = end.HasValue ? text[..end.Value] : text;
        var cleaned = ResponseBlockTokenizer.CleanRawPayload(slice);
        return cleaned.Length > 0 ? cleaned : null;
    }

    public static int PossibleTagStart(string text)
    {
        var idx = text.IndexOf('<');
        while (idx >= 0)
        {
            if (IsTagPrefix(text, idx, OpenTag) || OpenTagStartRegex.IsMatch(text[idx..]))
                return idx;
            idx = text.IndexOf('<', idx + 1);
        }
        return text.Length;
    }

    internal static bool IsTagPrefix(string text, int idx, string tag)
    {
        var rem = text.Length - idx;
        return rem < tag.Length && tag.StartsWith(text[idx..], StringComparison.OrdinalIgnoreCase);
    }

    internal static int? PayloadStart(string block, int end)
    {
        var start = 0;
        while (start < end && char.IsWhiteSpace(block[start]))
            start++;
        var prefixLen = end - start;
        if (prefixLen <= 3 && "```".StartsWith(block[start..end], StringComparison.Ordinal))
            return null;
        if (end - start >= 3 && string.Compare(block, start, "```", 0, 3, StringComparison.Ordinal) == 0)
        {
            var nl = block.IndexOf('\n', start, end - start);
            return nl < 0 ? null : nl + 1;
        }
        if (start < end && block[start] == '`')
        {
            while (start < end && (block[start] == '`' || char.IsWhiteSpace(block[start])))
                start++;
        }
        return start;
    }

    internal static int TrailingFenceStart(string block, int start, int end)
    {
        var fence = end;
        while (fence > start && char.IsWhiteSpace(block[fence - 1]))
            fence--;
        while (fence > start && (block[fence - 1] == '-' || char.ToLowerInvariant(block[fence - 1]) is >= 'a' and <= 'z'))
            fence--;
        var ticks = 0;
        while (ticks < 3 && fence > start && block[fence - 1] == '`')
        {
            fence--;
            ticks++;
        }
        if (ticks == 0)
            return end;
        while (fence > start && char.IsWhiteSpace(block[fence - 1]))
            fence--;
        return fence;
    }

    internal sealed class BlockScanner
    {
        private readonly int _start;
        private int _i;
        private bool _inString;

        public BlockScanner(int start)
        {
            _start = start;
            _i = start;
        }

        public (int? CloseStart, int ReadableEnd) Scan(string content)
        {
            var i = _i;
            var n = content.Length;
            var inString = _inString;
            try
            {
                while (i < n)
                {
                    if (inString)
                    {
                        var quote = content.IndexOf('"', i);
                        var escapeLimit = quote >= 0 ? quote - i : n - i;
                        var escape = content.IndexOf('\\', i, escapeLimit);
                        if (escape >= 0)
                        {
                            i = escape + 2;
                            continue;
                        }
                        if (quote < 0)
                        {
                            i = n;
                            break;
                        }
                        inString = false;
                        i = quote + 1;
                        continue;
                    }

                    var c = content[i];
                    if (c == '"')
                    {
                        inString = true;
                    }
                    else if (c == '<')
                    {
                        var tail = content[i..];
                        var m = CloseTagRegex.Match(tail);
                        if (m.Success && m.Index == 0)
                            return (i, i - _start);
                        if (IsTagPrefix(content, i, CloseTag) || CloseTagStartRegex.IsMatch(tail))
                            return (null, i - _start);
                    }
                    i++;
                }

                return (null, n - _start);
            }
            finally
            {
                _i = i;
                _inString = inString;
            }
        }
    }

    public static List<JsonObject> ParseBlockMessages(string jsonText)
    {
        var cleaned = CleanJsonPayload(jsonText);
        if (string.IsNullOrEmpty(cleaned))
        {
            throw new A2uiCompilationParseError("The direct JSON block is empty.", rawContent: jsonText);
        }

        JsonNode? parsed;
        try
        {
            parsed = DirectJsonJsonReader.ReadJson(cleaned);
        }
        catch (FormatException ex)
        {
            throw new A2uiCompilationParseError($"The direct JSON block is not JSON: {ex.Message}", rawContent: cleaned, innerException: ex);
        }

        if (parsed is JsonObject singleObj)
        {
            return [singleObj];
        }

        if (parsed is JsonArray arr)
        {
            if (arr.Count == 0)
            {
                throw new A2uiCompilationValidationError("A2UI JSON list is empty.", rawContent: cleaned);
            }

            var list = new List<JsonObject>(arr.Count);
            foreach (var item in arr)
            {
                if (item is not JsonObject itemObj)
                {
                    throw new A2uiCompilationValidationError(
                        $"Expected a list of JSON objects or a single JSON object, but got list containing {item?.GetType().Name ?? "null"}",
                        rawContent: cleaned);
                }

                list.Add((JsonObject)itemObj.DeepClone());
            }

            return list;
        }

        throw new A2uiCompilationValidationError(
            $"Expected a list of JSON objects or a single JSON object, but got {parsed?.GetType().Name ?? "null"}",
            rawContent: cleaned);
    }
}
