using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>Describes a single parameter accepted by an A2UI macro.</summary>
/// <param name="Name">Parameter property name exposed on the macro component schema.</param>
/// <param name="Kind">Semantic parameter kind controlling JSON Schema generation and argument coercion.</param>
/// <param name="Required">Whether the parameter must be supplied when invoking the macro.</param>
/// <param name="DefaultValue">Default value substituted when an optional parameter is omitted.</param>
/// <param name="Description">Optional human-readable description included in generated JSON Schema.</param>
/// <param name="EnumValues">Allowed literal values for <see cref="MacroParameterKind.Enum"/> or constrained string parameters.</param>
/// <param name="CustomSchema">Optional explicit JSON Schema overriding schema synthesis from <paramref name="Kind"/>.</param>
/// <param name="ProtocolFamily">Optional protocol family tag enforced when validating macro compatibility.</param>
public sealed record MacroParameter(
    string Name,
    MacroParameterKind Kind = MacroParameterKind.Any,
    bool Required = true,
    object? DefaultValue = null,
    string? Description = null,
    IReadOnlyList<object>? EnumValues = null,
    JsonObject? CustomSchema = null,
    MacroVersionFamily? ProtocolFamily = null)
{
    /// <summary>Default JSON Schema reference prefix pointing to A2UI <c>common_types.json</c> definitions.</summary>
    public const string DefaultCommonRefPrefix = "common_types.json#/$defs/";

    /// <summary>Synthesizes the JSON Schema property definition for this parameter.</summary>
    public JsonObject ToJsonSchema(string refPrefix = DefaultCommonRefPrefix, bool useV10 = false)
    {
        JsonObject schema;
        if (CustomSchema is not null)
        {
            schema = (JsonObject)CustomSchema.DeepClone();
            if (!string.IsNullOrEmpty(Description) && !schema.ContainsKey("description"))
            {
                schema["description"] = Description;
            }
            return schema;
        }

        var childRef = useV10 ? "Child" : "ComponentId";

        schema = Kind switch
        {
            MacroParameterKind.String => BuildStringSchema(),
            MacroParameterKind.Integer => new JsonObject { ["type"] = "integer" },
            MacroParameterKind.Number => new JsonObject { ["type"] = "number" },
            MacroParameterKind.Boolean => new JsonObject { ["type"] = "boolean" },
            MacroParameterKind.Enum => BuildEnumSchema(),
            MacroParameterKind.Component => new JsonObject { ["$ref"] = $"{refPrefix}{childRef}" },
            MacroParameterKind.ComponentList => new JsonObject { ["$ref"] = $"{refPrefix}ChildList" },
            MacroParameterKind.ChildList => new JsonObject { ["$ref"] = $"{refPrefix}ChildList" },
            MacroParameterKind.DynamicChildList => new JsonObject { ["$ref"] = $"{refPrefix}ChildList" },
            MacroParameterKind.Action => new JsonObject { ["$ref"] = $"{refPrefix}Action" },
            MacroParameterKind.DynamicString => new JsonObject { ["$ref"] = $"{refPrefix}DynamicString" },
            MacroParameterKind.DynamicNumber => new JsonObject { ["$ref"] = $"{refPrefix}DynamicNumber" },
            MacroParameterKind.DynamicBoolean => new JsonObject { ["$ref"] = $"{refPrefix}DynamicBoolean" },
            MacroParameterKind.DynamicStringList => new JsonObject { ["$ref"] = $"{refPrefix}DynamicStringList" },
            MacroParameterKind.DynamicValue => new JsonObject { ["$ref"] = $"{refPrefix}DynamicValue" },
            MacroParameterKind.DataBinding => new JsonObject { ["$ref"] = $"{refPrefix}DataBinding" },
            MacroParameterKind.FunctionCall => new JsonObject { ["$ref"] = $"{refPrefix}FunctionCall" },
            MacroParameterKind.CheckRule => new JsonObject { ["$ref"] = $"{refPrefix}CheckRule" },
            MacroParameterKind.CheckRuleList => new JsonObject
            {
                ["type"] = "array",
                ["items"] = new JsonObject { ["$ref"] = $"{refPrefix}CheckRule" },
            },
            MacroParameterKind.Accessibility => new JsonObject { ["$ref"] = $"{refPrefix}AccessibilityAttributes" },
            MacroParameterKind.Extensions => new JsonObject { ["$ref"] = $"{refPrefix}Extensions" },
            MacroParameterKind.Object => new JsonObject { ["type"] = "object" },
            MacroParameterKind.Array => new JsonObject { ["type"] = "array" },
            MacroParameterKind.StringArray => new JsonObject
            {
                ["type"] = "array",
                ["items"] = new JsonObject { ["type"] = "string" },
            },
            MacroParameterKind.Any => new JsonObject(),
            _ => new JsonObject { ["type"] = "string" },
        };

        if (!string.IsNullOrEmpty(Description))
        {
            schema["description"] = Description;
        }

        return schema;
    }

    private JsonObject BuildStringSchema()
    {
        var schema = new JsonObject { ["type"] = "string" };
        if (EnumValues is { Count: > 0 })
        {
            schema["enum"] = BuildEnumArray(EnumValues);
        }
        return schema;
    }

    private JsonObject BuildEnumSchema()
    {
        var schema = new JsonObject();
        if (EnumValues is { Count: > 0 })
        {
            if (EnumValues.All(v => v is string))
            {
                schema["type"] = "string";
            }
            else if (EnumValues.All(v => v is int or long or double or float or decimal))
            {
                schema["type"] = "number";
            }
            schema["enum"] = BuildEnumArray(EnumValues);
        }
        else
        {
            schema["type"] = "string";
        }
        return schema;
    }

    private static JsonArray BuildEnumArray(IReadOnlyList<object> values)
    {
        var arr = new JsonArray();
        foreach (var v in values)
        {
            arr.Add(v switch
            {
                string s => JsonValue.Create(s),
                int i => JsonValue.Create(i),
                long l => JsonValue.Create(l),
                double d => JsonValue.Create(d),
                float f => JsonValue.Create(f),
                decimal m => JsonValue.Create(m),
                bool b => JsonValue.Create(b),
                JsonNode n => n.DeepClone(),
                _ => JsonValue.Create(v.ToString()),
            });
        }
        return arr;
    }
}
