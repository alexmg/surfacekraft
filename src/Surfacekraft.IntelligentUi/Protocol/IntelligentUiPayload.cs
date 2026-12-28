using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Parsed parameter payload for a <c>generateSandboxedUi</c> Intelligent UI tool call.
/// </summary>
public sealed class IntelligentUiPayload
{
    /// <summary>Gets or sets the optional concise widget title for multi-turn continuity summaries.</summary>
    public string? Title { get; init; }

    /// <summary>Gets or sets an optional one-sentence summary of what the widget displays or computes.</summary>
    public string? Summary { get; init; }

    /// <summary>Gets or sets optional external library names used by the widget (for example, <c>chart.js</c>, <c>d3</c>).</summary>
    public IReadOnlyList<string>? Libraries { get; init; }

    /// <summary>Gets or sets the initial placeholder height in pixels before sandbox auto-sizing.</summary>
    public double? InitialHeight { get; init; }

    /// <summary>Gets or sets optional placeholder progress messages displayed while styles and markup stream.</summary>
    public IReadOnlyList<string>? PlaceholderMessages { get; init; }

    /// <summary>Gets or sets the complete CSS stylesheet injected into the sandbox head.</summary>
    public string? Css { get; init; }

    /// <summary>Gets or sets the HTML markup rendered in the sandbox body.</summary>
    public string? Html { get; init; }

    /// <summary>Gets or sets reusable JavaScript helper functions executed as a classic script once the final sandbox mounts.</summary>
    public string? JsFunctions { get; init; }

    /// <summary>Gets or sets ordered JavaScript expressions evaluated sequentially after <see cref="JsFunctions"/>.</summary>
    public IReadOnlyList<string>? JsExpressions { get; init; }

    /// <summary>
    /// Materializes an <see cref="IntelligentUiPayload"/> from a tool-call argument dictionary
    /// (such as <see cref="Microsoft.Extensions.AI.FunctionCallContent.Arguments"/>) without reflection.
    /// </summary>
    public static IntelligentUiPayload FromArguments(IDictionary<string, object?>? arguments)
    {
        if (arguments is null || arguments.Count == 0)
        {
            return new IntelligentUiPayload();
        }

        return new IntelligentUiPayload
        {
            Title = TryGetString(arguments, "title"),
            Summary = TryGetString(arguments, "summary"),
            Libraries = TryGetStringList(arguments, "libraries"),
            InitialHeight = TryGetDouble(arguments, "initialHeight"),
            PlaceholderMessages = TryGetStringList(arguments, "placeholderMessages"),
            Css = TryGetString(arguments, "css"),
            Html = TryGetString(arguments, "html"),
            JsFunctions = TryGetString(arguments, "jsFunctions"),
            JsExpressions = TryGetStringList(arguments, "jsExpressions"),
        };
    }

    private static double? TryGetDouble(IDictionary<string, object?> args, string key)
    {
        if (!args.TryGetValue(key, out var raw) || raw is null)
        {
            return null;
        }

        double? value = raw switch
        {
            double d => d,
            float f => f,
            int i => i,
            long l => l,
            decimal m => (double)m,
            JsonElement { ValueKind: JsonValueKind.Number } el when el.TryGetDouble(out var d) => d,
            JsonValue jv when jv.TryGetValue<double>(out var d) => d,
            string s when double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) => d,
            _ => null,
        };

        return value is { } num && double.IsFinite(num) ? num : null;
    }

    private static string? TryGetString(IDictionary<string, object?> args, string key)
    {
        if (!args.TryGetValue(key, out var raw) || raw is null)
        {
            return null;
        }

        return raw switch
        {
            string s => s,
            JsonElement { ValueKind: JsonValueKind.String } el => el.GetString(),
            JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => null,
            JsonElement el => el.GetRawText(),
            JsonValue jv when jv.TryGetValue<string>(out var s) => s,
            JsonNode node => node.ToJsonString(),
            _ => Convert.ToString(raw, CultureInfo.InvariantCulture),
        };
    }

    private static IReadOnlyList<string>? TryGetStringList(IDictionary<string, object?> args, string key)
    {
        if (!args.TryGetValue(key, out var raw) || raw is null)
        {
            return null;
        }

        switch (raw)
        {
            case IReadOnlyList<string> list:
                return list;
            case IEnumerable<string> strings:
                return [.. strings];
            case JsonElement { ValueKind: JsonValueKind.Array } el:
            {
                var items = new List<string>();
                foreach (var item in el.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        items.Add(item.GetString() ?? string.Empty);
                    }
                    else if (item.ValueKind != JsonValueKind.Null && item.ValueKind != JsonValueKind.Undefined)
                    {
                        items.Add(item.GetRawText());
                    }
                }

                return items;
            }
            case JsonArray arr:
            {
                var items = new List<string>(arr.Count);
                foreach (var item in arr)
                {
                    if (item is JsonValue jv && jv.TryGetValue<string>(out var s))
                    {
                        items.Add(s);
                    }
                    else if (item is not null)
                    {
                        items.Add(item.ToJsonString());
                    }
                }

                return items;
            }
            case IEnumerable<object?> objects:
            {
                var items = new List<string>();
                foreach (var item in objects)
                {
                    if (item is string s)
                    {
                        items.Add(s);
                    }
                    else if (item is JsonElement { ValueKind: JsonValueKind.String } el)
                    {
                        items.Add(el.GetString() ?? string.Empty);
                    }
                    else if (item is not null)
                    {
                        var text = Convert.ToString(item, CultureInfo.InvariantCulture);
                        if (text is not null)
                        {
                            items.Add(text);
                        }
                    }
                }

                return items;
            }
            default:
                return null;
        }
    }
}
