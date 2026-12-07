using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Parser;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;

/// <summary>
/// Helpers for detecting, stripping, scanning, and parsing <c>&lt;a2ui-json&gt;</c> blocks in Direct JSON responses.
/// </summary>
public static partial class DirectJsonBlocks
{
    /// <summary>
    /// Opening XML-style sentinel tag for Direct JSON blocks.
    /// </summary>
    public const string OpenTag = "<a2ui-json>";

    /// <summary>
    /// Closing XML-style sentinel tag for Direct JSON blocks.
    /// </summary>
    public const string CloseTag = "</a2ui-json>";

    /// <summary>
    /// Regular expression matching an opening <c>&lt;a2ui-json&gt;</c> tag with optional attributes.
    /// </summary>
    public static readonly Regex OpenTagRegex = new(@"<a2ui-json(?:\s[^>]*)?>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Regular expression matching a closing <c>&lt;/a2ui-json&gt;</c> tag.
    /// </summary>
    public static readonly Regex CloseTagRegex = new(@"</a2ui-json\s*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Regular expression matching a partial opening <c>&lt;a2ui-json ...</c> tag at the end of a streaming chunk.
    /// </summary>
    public static readonly Regex OpenTagStartRegex = new(@"<a2ui-json\s[^>]*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CloseTagStartRegex = new(@"</a2ui-json\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Strips surrounding markdown code fences and whitespace from a Direct JSON payload slice.
    /// </summary>
    /// <param name="text">The raw block text.</param>
    /// <param name="end">Optional exclusive end index within <paramref name="text"/>.</param>
    /// <returns>The cleaned JSON payload, or <c>null</c> if empty.</returns>
    public static string? CleanJsonPayload(string text, int? end = null)
    {
        var slice = end.HasValue ? text[..end.Value] : text;
        var cleaned = ResponseBlockTokenizer.CleanRawPayload(slice);
        return cleaned.Length > 0 ? cleaned : null;
    }

    /// <summary>
    /// Returns the index in <paramref name="text"/> where a partial <c>&lt;a2ui-json&gt;</c> opening tag may begin,
    /// or <c>text.Length</c> if no trailing tag prefix is present.
    /// </summary>
    /// <param name="text">The text buffer to inspect.</param>
    /// <returns>The start index to hold back from text emission, or <c>text.Length</c>.</returns>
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

    /// <summary>
    /// Parses a Direct JSON block payload into a list of A2UI JSON message objects.
    /// Accepts either a single JSON object or a non-empty JSON array of objects.
    /// </summary>
    /// <param name="jsonText">The raw block text to parse.</param>
    /// <returns>The parsed list of message <see cref="JsonObject"/> instances.</returns>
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
