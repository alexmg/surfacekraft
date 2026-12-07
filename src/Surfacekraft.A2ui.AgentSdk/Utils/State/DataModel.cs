using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Utils;

/// <summary>
/// Manages a surface's JSON data model with RFC 6901 JSON Pointer read and write operations.
/// </summary>
public sealed class DataModel
{
    /// <summary>Maximum array index permitted when auto-expanding arrays via JSON Pointer writes.</summary>
    public const int MaxArrayIndex = 10_000;

    private static readonly HashSet<string> ForbiddenKeys = new(StringComparer.Ordinal)
    {
        "__proto__",
        "constructor",
        "prototype",
    };

    private static readonly Regex PointerRegex =
        new("^(?:/(?:[^~/]|~0|~1)*)*$", RegexOptions.Compiled);

    private JsonObject _data;

    /// <summary>Initializes a new <see cref="DataModel"/>, optionally cloning <paramref name="initialData"/>.</summary>
    public DataModel(JsonObject? initialData = null)
    {
        _data = initialData is not null
            ? (JsonObject)initialData.DeepClone()
            : new JsonObject();
    }

    /// <summary>Gets a deep-cloned copy of the underlying root JSON data object.</summary>
    public JsonObject RawData => (JsonObject)_data.DeepClone();

    internal JsonObject InternalData
    {
        get => _data;
        set => _data = value;
    }

    /// <summary>Reads a deep-cloned value at RFC 6901 JSON Pointer <paramref name="path"/>, or <c>null</c> if missing.</summary>
    public JsonNode? Get(string path = "/")
    {
        if (string.IsNullOrEmpty(path) || path == "/")
        {
            return _data.DeepClone();
        }

        var segments = ParsePath(path);
        JsonNode? current = _data;
        foreach (var seg in segments)
        {
            if (current is null)
            {
                return null;
            }

            if (current is JsonObject obj)
            {
                if (!obj.TryGetPropertyValue(seg, out current))
                {
                    return null;
                }
            }
            else if (current is JsonArray arr)
            {
                if (!TryParseArrayIndex(seg, out var idx) || idx < 0 || idx >= arr.Count)
                {
                    return null;
                }

                current = arr[idx];
            }
            else
            {
                return null;
            }
        }

        return current?.DeepClone();
    }

    /// <summary>Determines whether <paramref name="path"/> exists in the data model.</summary>
    public bool HasPath(string path = "/")
    {
        if (string.IsNullOrEmpty(path) || path == "/")
        {
            return true;
        }

        try
        {
            var segments = ParsePath(path);
            JsonNode? current = _data;
            foreach (var seg in segments)
            {
                if (current is JsonObject obj)
                {
                    if (!obj.TryGetPropertyValue(seg, out current))
                    {
                        return false;
                    }
                }
                else if (current is JsonArray arr)
                {
                    if (!TryParseArrayIndex(seg, out var idx) || idx < 0 || idx >= arr.Count)
                    {
                        return false;
                    }

                    current = arr[idx];
                }
                else
                {
                    return false;
                }
            }

            return true;
        }
        catch (A2uiError)
        {
            return false;
        }
    }

    /// <summary>Sets or replaces the value at JSON Pointer <paramref name="path"/>, removing it when <paramref name="value"/> is <c>null</c>.</summary>
    public void Set(string path, JsonNode? value)
    {
        if (string.IsNullOrEmpty(path) || path == "/")
        {
            if (value is null)
            {
                _data = new JsonObject();
            }
            else if (value is JsonObject obj)
            {
                _data = (JsonObject)obj.DeepClone();
            }
            else
            {
                throw new A2uiDataError("Cannot set root data model to a non-object value.");
            }

            return;
        }

        var segments = ParsePath(path);
        if (value is null && !HasPath(path))
        {
            return;
        }

        JsonNode current = _data;

        for (var i = 0; i < segments.Count - 1; i++)
        {
            var seg = segments[i];
            var nextSeg = segments[i + 1];
            var nextIsNumeric = TryParseArrayIndex(nextSeg, out _);

            if (current is JsonObject obj)
            {
                if (!obj.TryGetPropertyValue(seg, out var child) || child is null)
                {
                    child = nextIsNumeric ? new JsonArray() : new JsonObject();
                    obj[seg] = child;
                }
                else if (child is not (JsonObject or JsonArray))
                {
                    throw new A2uiDataError(
                        $"Cannot set path '{path}': segment '{seg}' is a primitive value.");
                }

                current = child;
            }
            else if (current is JsonArray arr)
            {
                if (!TryParseArrayIndex(seg, out var idx))
                {
                    throw new A2uiDataError(
                        $"Cannot use non-numeric segment '{seg}' on an array in path '{path}'.");
                }

                if (idx > MaxArrayIndex)
                {
                    throw new A2uiDataError(
                        $"Array index {idx} exceeds maximum allowed index ({MaxArrayIndex}) in path '{path}'.");
                }

                while (arr.Count <= idx)
                {
                    arr.Add(null);
                }

                var child = arr[idx];
                if (child is null)
                {
                    child = nextIsNumeric ? new JsonArray() : new JsonObject();
                    arr[idx] = child;
                }
                else if (child is not (JsonObject or JsonArray))
                {
                    throw new A2uiDataError(
                        $"Cannot set path '{path}': segment '{seg}' is a primitive value.");
                }

                current = child;
            }
        }

        var lastSeg = segments[^1];
        if (current is JsonObject lastObj)
        {
            if (value is null)
            {
                lastObj.Remove(lastSeg);
            }
            else
            {
                lastObj[lastSeg] = value.DeepClone();
            }
        }
        else if (current is JsonArray lastArr)
        {
            if (!TryParseArrayIndex(lastSeg, out var idx))
            {
                throw new A2uiDataError(
                    $"Cannot use non-numeric segment '{lastSeg}' on an array in path '{path}'.");
            }

            if (idx > MaxArrayIndex)
            {
                throw new A2uiDataError(
                    $"Array index {idx} exceeds maximum allowed index ({MaxArrayIndex}) in path '{path}'.");
            }

            while (lastArr.Count <= idx)
            {
                lastArr.Add(null);
            }

            lastArr[idx] = value?.DeepClone();
        }
    }

    /// <summary>Deletes the entry at JSON Pointer <paramref name="path"/>.</summary>
    public void Delete(string path) => Set(path, null);

    /// <summary>Parses and unescapes an RFC 6901 JSON Pointer path into segments, validating against forbidden keys.</summary>
    public static IReadOnlyList<string> ParsePath(string path)
    {
        if (string.IsNullOrEmpty(path) || path == "/")
        {
            return [];
        }

        if (!PointerRegex.IsMatch(path))
        {
            throw new A2uiValidationError(
                $"Invalid JSON Pointer syntax: '{path}'. Path must start with '/' and have valid '~0'/'~1' escapes.",
                details: [new A2uiErrorDetail("/path", "VALIDATION_FAILED", $"Invalid JSON Pointer syntax: '{path}'. Path must start with '/' and have valid '~0'/'~1' escapes.")],
                code: "VALIDATION_FAILED",
                path: "/path");
        }

        var rawSegments = path[1..].Split('/');
        var segments = new List<string>(rawSegments.Length);
        foreach (var raw in rawSegments)
        {
            var unescaped = raw.Replace("~1", "/").Replace("~0", "~");
            if (ForbiddenKeys.Contains(unescaped))
            {
                throw new A2uiDataError(
                    $"Forbidden key '{unescaped}' in JSON Pointer '{path}'.");
            }

            segments.Add(unescaped);
        }

        return segments;
    }

    private static bool TryParseArrayIndex(string segment, out int index)
    {
        if (segment == "0")
        {
            index = 0;
            return true;
        }

        if (segment.Length > 0 &&
            segment[0] != '0' &&
            segment.All(char.IsAsciiDigit) &&
            int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out index))
        {
            return true;
        }

        index = -1;
        return false;
    }
}
