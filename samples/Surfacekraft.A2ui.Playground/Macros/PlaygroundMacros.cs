using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

namespace Surfacekraft.A2ui.Playground.Macros;

/// <summary>
/// Server-side A2UI v1.0 macro definitions for the Surfacekraft Playground, aligned with
/// <c>samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/macros/macros.ts</c>.
/// Each macro expands into standard Playground primitive components so the browser renders
/// plain A2UI 1.0 components without any macro-specific client code.
/// </summary>
public static class PlaygroundMacros
{
    public static readonly IReadOnlySet<string> ExpandedMacroNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "FlightCard",
        "ProductCard",
    };

    public static readonly IReadOnlyList<MacroDefinition> All =
    [
        CreateFlightCard(),
        CreateProductCard(),
    ];

    private static MacroDefinition CreateFlightCard() =>
        new(
            name: "FlightCard",
            expand: ExpandFlightCard,
            parameters:
            [
                new MacroParameter("airline", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("flightNumber", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("from", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("to", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("fromCity", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("toCity", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("depart", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("arrive", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("duration", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("stops", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter("price", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("cabin", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("date", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("badge", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("actionLabel", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("onAction", MacroParameterKind.Action, Required: false),
            ],
            description: "Flight itinerary: airline, flight number, origin and destination codes with times, duration, stops, price and a select button. One per flight option. Macro: expands into standard components.",
            targetVersion: MacroVersionFamily.V10);

    private static MacroNode ExpandFlightCard(MacroContext ctx)
    {
        var airline = ctx.Get("airline");
        var flightNumber = ctx.Get("flightNumber");
        var from = ctx.Get("from");
        var to = ctx.Get("to");
        var fromCity = ctx.Get("fromCity");
        var toCity = ctx.Get("toCity");
        var depart = ctx.Get("depart");
        var arrive = ctx.Get("arrive");
        var duration = ctx.Get("duration");
        var stopsRaw = ctx.Get("stops");
        var price = ctx.Get("price");
        var cabin = ctx.Get("cabin");
        var date = ctx.Get("date");
        var badge = ctx.Get("badge");
        var actionLabel = ctx.Get("actionLabel");
        var onAction = ctx.GetOptionalAction("onAction");

        var stopsLabel = DeriveNumber(
            stopsRaw,
            n => n == 0 ? "Nonstop" : n == 1 ? "1 stop" : $"{FormatWholeOrDecimal(n)} stops",
            "v == 0 ? 'Nonstop' : v == 1 ? '1 stop' : v + ' stops'");

        var stopsColor = DeriveNumber(
            stopsRaw,
            n => n == 0 ? "success" : "warning",
            "v == 0 ? 'success' : 'warning'");

        var meta = Join("  ·  ", flightNumber, cabin);

        static MacroNode Endpoint(object? code, object? time, object? city, string align) =>
            H("Column", new Dictionary<string, object?> { ["gap"] = 0.5, ["align"] = align },
                H("Title", new Dictionary<string, object?> { ["text"] = code, ["size"] = "xl" }),
                H("Text", new Dictionary<string, object?> { ["text"] = time, ["fontWeight"] = "semibold", ["tabularNums"] = true }),
                Given(city) ? H("Caption", new Dictionary<string, object?> { ["text"] = city }) : null);

        return H("Card", new Dictionary<string, object?> { ["gap"] = 3 },
            H("Row", new Dictionary<string, object?> { ["justify"] = "spaceBetween", ["align"] = "center", ["gap"] = 3 },
                H("Row", new Dictionary<string, object?> { ["align"] = "center", ["gap"] = 2.5 },
                    H("Icon", new Dictionary<string, object?> { ["name"] = "plane", ["size"] = "lg", ["color"] = "primary" }),
                    H("Column", new Dictionary<string, object?> { ["gap"] = 0 },
                        H("Title", new Dictionary<string, object?> { ["text"] = airline, ["size"] = "sm" }),
                        Given(meta) ? H("Caption", new Dictionary<string, object?> { ["text"] = meta }) : null)),
                Given(badge) ? H("Badge", new Dictionary<string, object?> { ["label"] = badge, ["color"] = "success", ["variant"] = "soft" }) : null),
            H("Row", new Dictionary<string, object?> { ["justify"] = "spaceBetween", ["align"] = "center", ["gap"] = 3 },
                Endpoint(from, depart, fromCity, "start"),
                H("Column", new Dictionary<string, object?> { ["gap"] = 1, ["align"] = "center" },
                    Given(duration) ? H("Caption", new Dictionary<string, object?> { ["text"] = duration }) : null,
                    H("Icon", new Dictionary<string, object?> { ["name"] = "arrow-right", ["color"] = "secondary" }),
                    Given(stopsRaw) ? H("Badge", new Dictionary<string, object?>
                    {
                        ["label"] = stopsLabel,
                        ["color"] = stopsColor,
                        ["variant"] = "soft",
                        ["size"] = "sm",
                    }) : null),
                Endpoint(to, arrive, toCity, "end")),
            H("Divider"),
            H("Row", new Dictionary<string, object?> { ["justify"] = "spaceBetween", ["align"] = "center", ["gap"] = 3 },
                H("Column", new Dictionary<string, object?> { ["gap"] = 0 },
                    Given(date) ? H("Caption", new Dictionary<string, object?> { ["text"] = date }) : null,
                    Given(price) ? H("Title", new Dictionary<string, object?> { ["text"] = price, ["size"] = "lg" }) : null),
                onAction is not null ? H("Button", new Dictionary<string, object?>
                {
                    ["label"] = Given(actionLabel) ? actionLabel : "Select flight",
                    ["variant"] = "primary",
                    ["size"] = "sm",
                    ["onClick"] = onAction,
                }) : null));
    }

    private static MacroDefinition CreateProductCard() =>
        new(
            name: "ProductCard",
            expand: ExpandProductCard,
            parameters:
            [
                new MacroParameter("name", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("price", MacroParameterKind.DynamicString, Required: true),
                new MacroParameter("compareAt", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("image", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("rating", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter("reviews", MacroParameterKind.DynamicNumber, Required: false),
                new MacroParameter("badge", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("specs", MacroParameterKind.Any, Required: false),
                new MacroParameter("actionLabel", MacroParameterKind.DynamicString, Required: false),
                new MacroParameter("onAction", MacroParameterKind.Action, Required: false),
            ],
            description: "Product tile: name, price (and compare-at), rating, short specs, badge, buy button. One per item when comparing products. price and compareAt are display text like \"$399\"; specs is a list of short strings. Macro: expands into standard components.",
            targetVersion: MacroVersionFamily.V10);

    private static MacroNode ExpandProductCard(MacroContext ctx)
    {
        var name = ctx.Get("name");
        var price = ctx.Get("price");
        var compareAt = ctx.Get("compareAt");
        var image = ctx.Get("image");
        var ratingRaw = ctx.Get("rating");
        var reviewsRaw = ctx.Get("reviews");
        var badge = ctx.Get("badge");
        var specs = ctx.Get("specs");
        var actionLabel = ctx.Get("actionLabel");
        var onAction = ctx.GetOptionalAction("onAction");

        var ratingText = DeriveNumber(
            ratingRaw,
            n => n.ToString("0.0", CultureInfo.InvariantCulture),
            "round(v * 10) / 10");

        var reviewsText = DeriveNumber(
            reviewsRaw,
            n => $"({n.ToString("N0", CultureInfo.GetCultureInfo("en-US"))} reviews)",
            "'(' + v + ' reviews)'");

        return H("Card", new Dictionary<string, object?> { ["gap"] = 3 },
            Given(image) ? H("Image", new Dictionary<string, object?>
            {
                ["url"] = image,
                ["description"] = name,
                ["aspectRatio"] = "4/3",
                ["fit"] = "cover",
                ["radius"] = "lg",
            }) : null,
            H("Row", new Dictionary<string, object?> { ["justify"] = "spaceBetween", ["align"] = "start", ["gap"] = 2 },
                H("Title", new Dictionary<string, object?> { ["text"] = name, ["size"] = "md" }),
                Given(badge) ? H("Badge", new Dictionary<string, object?> { ["label"] = badge, ["color"] = "discovery", ["variant"] = "soft" }) : null),
            Given(ratingRaw) ? H("Row", new Dictionary<string, object?> { ["align"] = "center", ["gap"] = 1 },
                H("Icon", new Dictionary<string, object?> { ["name"] = "star", ["size"] = "sm", ["color"] = "warning" }),
                H("Text", new Dictionary<string, object?> { ["text"] = ratingText, ["size"] = "sm", ["fontWeight"] = "medium" }),
                Given(reviewsRaw) ? H("Caption", new Dictionary<string, object?> { ["text"] = reviewsText }) : null) : null,
            Given(specs) ? H("List", new Dictionary<string, object?> { ["items"] = specs, ["marker"] = "bullet" }) : null,
            H("Row", new Dictionary<string, object?> { ["justify"] = "spaceBetween", ["align"] = "center", ["gap"] = 3, ["wrap"] = "wrap" },
                H("Row", new Dictionary<string, object?> { ["align"] = "baseline", ["gap"] = 2 },
                    H("Title", new Dictionary<string, object?> { ["text"] = price, ["size"] = "lg" }),
                    Given(compareAt) ? H("Text", new Dictionary<string, object?>
                    {
                        ["text"] = compareAt,
                        ["lineThrough"] = true,
                        ["color"] = "secondary",
                        ["size"] = "sm",
                    }) : null),
                onAction is not null ? H("Button", new Dictionary<string, object?>
                {
                    ["label"] = Given(actionLabel) ? actionLabel : "Add to cart",
                    ["icon"] = "shopping-bag",
                    ["variant"] = "primary",
                    ["size"] = "sm",
                    ["onClick"] = onAction,
                }) : null));
    }

    // =========================================================================
    // Macro Authoring Helpers (mirroring A2UI Playground macro.ts)
    // =========================================================================

    private static MacroNode H(
        string component,
        IDictionary<string, object?>? props = null,
        params MacroNode?[] children)
    {
        var cleanProps = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (props is not null)
        {
            foreach (var (key, value) in props)
            {
                if (value is not null)
                {
                    cleanProps[key] = value;
                }
            }
        }

        var kids = children.Where(c => c is not null).Cast<MacroNode>().ToList();
        if (kids.Count > 0)
        {
            cleanProps["children"] = kids;
        }

        return new MacroNode(component, cleanProps, protocolFamily: MacroVersionFamily.V10);
    }

    private static bool IsDynamic(object? value) =>
        value switch
        {
            MacroDataBinding or MacroFunctionCall => true,
            JsonObject obj => obj.ContainsKey("@path") || obj.ContainsKey("@call"),
            _ => false,
        };

    private static bool Given(object? value) =>
        value switch
        {
            null => false,
            string s => s.Length > 0,
            JsonValue jv when jv.GetValueKind() == JsonValueKind.String => jv.GetValue<string>().Length > 0,
            JsonArray arr => arr.Count > 0,
            IReadOnlyCollection<object?> col => col.Count > 0,
            _ => true,
        };

    private static object? DeriveNumber(
        object? value,
        Func<double, object> literal,
        string expression,
        string varName = "v")
    {
        if (value is null)
        {
            return null;
        }

        if (IsDynamic(value))
        {
            return new MacroFunctionCall(
                Call: "calc",
                Args: new JsonObject
                {
                    ["expression"] = expression,
                    [varName] = SerializeDynamic(value),
                },
                ProtocolFamily: MacroVersionFamily.V10);
        }

        var num = value switch
        {
            double d => d,
            float f => f,
            long l => l,
            int i => i,
            decimal m => (double)m,
            JsonValue jv when jv.TryGetValue<double>(out var d) => d,
            _ => Convert.ToDouble(value, CultureInfo.InvariantCulture),
        };

        return literal(num);
    }

    private static object? Join(string separator, params object?[] parts)
    {
        var present = parts.Where(Given).ToList();
        if (present.Count == 0)
        {
            return null;
        }

        if (!present.Any(IsDynamic))
        {
            return string.Join(separator, present.Select(p => Convert.ToString(p, CultureInfo.InvariantCulture) ?? string.Empty));
        }

        var segments = new List<string>(present.Count);
        foreach (var part in present)
        {
            if (part is MacroDataBinding db)
            {
                segments.Add($"${{{db.Path}}}");
            }
            else if (part is JsonObject obj && obj["@path"] is JsonValue pv && pv.GetValueKind() == JsonValueKind.String)
            {
                segments.Add($"${{{pv.GetValue<string>()}}}");
            }
            else if (IsDynamic(part))
            {
                return present[0];
            }
            else
            {
                var literalStr = Convert.ToString(part, CultureInfo.InvariantCulture) ?? string.Empty;
                segments.Add(literalStr.Replace("${", "\\${", StringComparison.Ordinal));
            }
        }

        return new MacroFunctionCall(
            Call: "formatString",
            Args: new JsonObject { ["value"] = string.Join(separator, segments) },
            ProtocolFamily: MacroVersionFamily.V10);
    }

    private static JsonNode? SerializeDynamic(object? value) =>
        value switch
        {
            MacroDataBinding db => db.ToJson(useV10: true),
            MacroFunctionCall fn => fn.ToJson(useV10: true),
            JsonNode jn => jn.DeepClone(),
            _ => JsonSerializer.SerializeToNode(value),
        };

    private static string FormatWholeOrDecimal(double value) =>
        Math.Truncate(value) == value
            ? ((long)value).ToString(CultureInfo.InvariantCulture)
            : value.ToString(CultureInfo.InvariantCulture);
}
