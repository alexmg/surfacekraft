using System.Text.Json;
using System.Text.Json.Nodes;
using A2UI.AgentSdk.Exceptions;

namespace A2UI.AgentSdk.Transformers.Macros;

/// <summary>Supported parameter kinds for an A2UI <see cref="MacroDefinition"/>.</summary>
public enum MacroParameterKind
{
    String,
    Integer,
    Number,
    Boolean,
    Enum,
    Component,
    ComponentList,
    ChildList,
    DynamicChildList,
    Action,
    DynamicString,
    DynamicNumber,
    DynamicBoolean,
    DynamicStringList,
    DynamicValue,
    DataBinding,
    FunctionCall,
    CheckRule,
    CheckRuleList,
    Accessibility,
    Extensions,
    Object,
    Array,
    StringArray,
    Any,
}

/// <summary>Describes a single parameter accepted by an A2UI macro.</summary>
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

/// <summary>Coerces incoming wire <see cref="JsonNode"/> values to typed macro argument values.</summary>
internal static class MacroCoercion
{
    public static object? Coerce(
        JsonNode? rawValue,
        MacroParameter parameter,
        bool useV10,
        string macroName)
    {
        if (rawValue is null)
        {
            return null;
        }

        var family = useV10 ? MacroVersionFamily.V10 : MacroVersionFamily.V09;
        var bindingKey = useV10 ? "@path" : "path";
        var callKey = useV10 ? "@call" : "call";
        var dclTemplateKey = useV10 ? "componentId" : "template";

        switch (parameter.Kind)
        {
            case MacroParameterKind.String:
            case MacroParameterKind.Enum:
            {
                if (rawValue is JsonValue jv && jv.GetValueKind() == JsonValueKind.String)
                {
                    var s = jv.GetValue<string>();
                    ValidateEnumIfNeeded(s, parameter, macroName);
                    return s;
                }
                if (parameter.Kind == MacroParameterKind.Enum && rawValue is JsonValue numVal && numVal.GetValueKind() == JsonValueKind.Number)
                {
                    var d = numVal.GetValue<double>();
                    ValidateEnumIfNeeded(d, parameter, macroName);
                    return d;
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a string, got {rawValue.GetValueKind()}.");
            }

            case MacroParameterKind.Integer:
            {
                if (rawValue is JsonValue jv && jv.GetValueKind() == JsonValueKind.Number)
                {
                    if (jv.TryGetValue<long>(out var l))
                    {
                        return l;
                    }
                    if (jv.TryGetValue<double>(out var d) && Math.Floor(d) == d && d >= long.MinValue && d <= long.MaxValue)
                    {
                        return (long)d;
                    }
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects an integer, got {rawValue.GetValueKind()}.");
            }

            case MacroParameterKind.Number:
            {
                if (rawValue is JsonValue jv && jv.GetValueKind() == JsonValueKind.Number)
                {
                    if (jv.TryGetValue<double>(out var d))
                    {
                        return d;
                    }
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a number, got {rawValue.GetValueKind()}.");
            }

            case MacroParameterKind.Boolean:
            {
                if (rawValue is JsonValue jv && jv.GetValueKind() is JsonValueKind.True or JsonValueKind.False)
                {
                    return jv.GetValue<bool>();
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a boolean, got {rawValue.GetValueKind()}.");
            }

            case MacroParameterKind.Component:
            {
                if (rawValue is JsonValue jv && jv.GetValueKind() == JsonValueKind.String)
                {
                    var id = jv.GetValue<string>();
                    if (string.IsNullOrEmpty(id))
                    {
                        throw new A2uiValidationError(
                            $"Parameter '{parameter.Name}' of macro '{macroName}' expects a non-empty component ID.");
                    }
                    return new MacroComponentRef(id);
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a component ID string, got {rawValue.GetValueKind()}.");
            }

            case MacroParameterKind.ComponentList:
            {
                if (rawValue is JsonArray arr)
                {
                    return CoerceComponentRefList(arr, parameter.Name, macroName);
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a list of component IDs, got {rawValue.GetValueKind()}.");
            }

            case MacroParameterKind.DynamicChildList:
            {
                if (rawValue is JsonObject obj)
                {
                    return CoerceDynamicChildList(obj, useV10, family, parameter.Name, macroName);
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a DynamicChildList object, got {rawValue.GetValueKind()}.");
            }

            case MacroParameterKind.ChildList:
            {
                if (rawValue is JsonArray arr)
                {
                    return CoerceComponentRefList(arr, parameter.Name, macroName);
                }
                if (rawValue is JsonObject obj && (obj.ContainsKey("componentId") || obj.ContainsKey("template")))
                {
                    return CoerceDynamicChildList(obj, useV10, family, parameter.Name, macroName);
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a ChildList (array or template object), got {rawValue.GetValueKind()}.");
            }

            case MacroParameterKind.Action:
            {
                if (rawValue is JsonValue jv && jv.GetValueKind() == JsonValueKind.String)
                {
                    return MacroAction.FromEvent(jv.GetValue<string>(), family: family);
                }
                if (rawValue is JsonObject obj)
                {
                    return CoerceAction(obj, useV10, family, parameter.Name, macroName);
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects an Action, got {rawValue.GetValueKind()}.");
            }

            case MacroParameterKind.DataBinding:
            {
                if (rawValue is JsonObject obj && TryCoerceDataBinding(obj, bindingKey, family, out var binding))
                {
                    return binding;
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a DataBinding with '{bindingKey}'.");
            }

            case MacroParameterKind.FunctionCall:
            {
                if (rawValue is JsonObject obj && TryCoerceFunctionCall(obj, callKey, family, out var fc))
                {
                    return fc;
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a FunctionCall with '{callKey}'.");
            }

            case MacroParameterKind.DynamicString:
            {
                if (rawValue is JsonValue jv && jv.GetValueKind() == JsonValueKind.String)
                {
                    return jv.GetValue<string>();
                }
                if (rawValue is JsonObject obj)
                {
                    if (TryCoerceDataBinding(obj, bindingKey, family, out var db)) return db;
                    if (TryCoerceFunctionCall(obj, callKey, family, out var fc)) return fc;
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a DynamicString.");
            }

            case MacroParameterKind.DynamicNumber:
            {
                if (rawValue is JsonValue jv && jv.GetValueKind() == JsonValueKind.Number)
                {
                    return jv.TryGetValue<long>(out var l) ? (object)l : jv.GetValue<double>();
                }
                if (rawValue is JsonObject obj)
                {
                    if (TryCoerceDataBinding(obj, bindingKey, family, out var db)) return db;
                    if (TryCoerceFunctionCall(obj, callKey, family, out var fc)) return fc;
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a DynamicNumber.");
            }

            case MacroParameterKind.DynamicBoolean:
            {
                if (rawValue is JsonValue jv && jv.GetValueKind() is JsonValueKind.True or JsonValueKind.False)
                {
                    return jv.GetValue<bool>();
                }
                if (rawValue is JsonObject obj)
                {
                    if (TryCoerceDataBinding(obj, bindingKey, family, out var db)) return db;
                    if (TryCoerceFunctionCall(obj, callKey, family, out var fc)) return fc;
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a DynamicBoolean.");
            }

            case MacroParameterKind.DynamicStringList:
            {
                if (rawValue is JsonArray arr)
                {
                    var list = new List<string>(arr.Count);
                    foreach (var item in arr)
                    {
                        if (item is not JsonValue jv || jv.GetValueKind() != JsonValueKind.String)
                        {
                            throw new A2uiValidationError(
                                $"Parameter '{parameter.Name}' of macro '{macroName}' expects a list of strings.");
                        }
                        list.Add(jv.GetValue<string>());
                    }
                    return list;
                }
                if (rawValue is JsonObject obj)
                {
                    if (TryCoerceDataBinding(obj, bindingKey, family, out var db)) return db;
                    if (TryCoerceFunctionCall(obj, callKey, family, out var fc)) return fc;
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a DynamicStringList.");
            }

            case MacroParameterKind.DynamicValue:
            {
                if (rawValue is JsonObject obj)
                {
                    if (TryCoerceDataBinding(obj, bindingKey, family, out var db)) return db;
                    if (TryCoerceFunctionCall(obj, callKey, family, out var fc)) return fc;
                    // In v1.0 plain {"path": ...} and {"call": ...} remain untouched LiteralObject values.
                    return obj.DeepClone();
                }
                return rawValue.DeepClone();
            }

            case MacroParameterKind.CheckRule:
            {
                if (rawValue is JsonObject obj)
                {
                    return CoerceCheckRule(obj, parameter.Name, macroName);
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a CheckRule object.");
            }

            case MacroParameterKind.CheckRuleList:
            {
                if (rawValue is JsonArray arr)
                {
                    var result = new JsonArray();
                    foreach (var item in arr)
                    {
                        if (item is not JsonObject obj)
                        {
                            throw new A2uiValidationError(
                                $"Parameter '{parameter.Name}' of macro '{macroName}' expects CheckRule objects.");
                        }
                        result.Add(CoerceCheckRule(obj, parameter.Name, macroName));
                    }
                    return result;
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a CheckRule array.");
            }

            case MacroParameterKind.Accessibility:
            {
                if (rawValue is JsonObject obj)
                {
                    return (JsonObject)obj.DeepClone();
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects an AccessibilityAttributes object.");
            }

            case MacroParameterKind.Extensions:
            case MacroParameterKind.Object:
            {
                if (rawValue is JsonObject obj)
                {
                    return (JsonObject)obj.DeepClone();
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects an object.");
            }

            case MacroParameterKind.StringArray:
            {
                if (rawValue is JsonArray arr)
                {
                    var list = new List<string>(arr.Count);
                    foreach (var item in arr)
                    {
                        if (item is not JsonValue jv || jv.GetValueKind() != JsonValueKind.String)
                        {
                            throw new A2uiValidationError(
                                $"Parameter '{parameter.Name}' of macro '{macroName}' expects an array of strings.");
                        }
                        list.Add(jv.GetValue<string>());
                    }
                    return list;
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a string array.");
            }

            case MacroParameterKind.Array:
            {
                if (rawValue is JsonArray arr)
                {
                    return (JsonArray)arr.DeepClone();
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects an array.");
            }

            case MacroParameterKind.Any:
            default:
            {
                if (rawValue is JsonObject obj)
                {
                    if (obj.Count == 2
                        && obj.ContainsKey("path")
                        && obj.ContainsKey(dclTemplateKey)
                        && obj["path"] is JsonValue pJv && pJv.GetValueKind() == JsonValueKind.String && !string.IsNullOrEmpty(pJv.GetValue<string>())
                        && obj[dclTemplateKey] is JsonValue tJv && tJv.GetValueKind() == JsonValueKind.String && !string.IsNullOrEmpty(tJv.GetValue<string>()))
                    {
                        return new MacroDynamicChildList(pJv.GetValue<string>(), new MacroComponentRef(tJv.GetValue<string>()), family);
                    }
                    if (TryCoerceDataBinding(obj, bindingKey, family, out var db)) return db;
                    if (TryCoerceFunctionCall(obj, callKey, family, out var fc)) return fc;
                }
                return rawValue.DeepClone();
            }
        }
    }

    private static void ValidateEnumIfNeeded(object value, MacroParameter parameter, string macroName)
    {
        if (parameter.EnumValues is not { Count: > 0 })
        {
            return;
        }

        foreach (var allowed in parameter.EnumValues)
        {
            if (Equals(allowed, value))
            {
                return;
            }
            if (allowed is int ai && value is double vd && ai == vd)
            {
                return;
            }
            if (allowed is long al && value is double vd2 && al == vd2)
            {
                return;
            }
        }

        throw new A2uiValidationError(
            $"Parameter '{parameter.Name}' of macro '{macroName}' received unsupported enum value '{value}'.");
    }

    private static List<MacroNode> CoerceComponentRefList(JsonArray arr, string paramName, string macroName)
    {
        var result = new List<MacroNode>(arr.Count);
        foreach (var item in arr)
        {
            if (item is JsonValue jv && jv.GetValueKind() == JsonValueKind.String)
            {
                var id = jv.GetValue<string>();
                if (string.IsNullOrEmpty(id))
                {
                    throw new A2uiValidationError(
                        $"Parameter '{paramName}' of macro '{macroName}' contains an empty component ID.");
                }
                result.Add(new MacroComponentRef(id));
            }
            else
            {
                throw new A2uiValidationError(
                    $"Parameter '{paramName}' of macro '{macroName}' expects component ID strings.");
            }
        }
        return result;
    }

    private static MacroDynamicChildList CoerceDynamicChildList(
        JsonObject obj,
        bool useV10,
        MacroVersionFamily family,
        string paramName,
        string macroName)
    {
        if (obj["path"] is not JsonValue pathVal || pathVal.GetValueKind() != JsonValueKind.String)
        {
            throw new A2uiValidationError(
                $"Parameter '{paramName}' of macro '{macroName}' DynamicChildList requires a string 'path'.");
        }

        var tmplKey = useV10
            ? (obj.ContainsKey("componentId") ? "componentId" : "template")
            : (obj.ContainsKey("template") ? "template" : "componentId");

        if (obj[tmplKey] is not JsonValue tmplVal || tmplVal.GetValueKind() != JsonValueKind.String)
        {
            throw new A2uiValidationError(
                $"Parameter '{paramName}' of macro '{macroName}' DynamicChildList requires a string '{(useV10 ? "componentId" : "template")}'.");
        }

        var tmplId = tmplVal.GetValue<string>();
        if (string.IsNullOrEmpty(tmplId))
        {
            throw new A2uiValidationError(
                $"Parameter '{paramName}' of macro '{macroName}' DynamicChildList requires a non-empty template component ID.");
        }

        return new MacroDynamicChildList(pathVal.GetValue<string>(), new MacroComponentRef(tmplId), family);
    }

    private static bool TryCoerceDataBinding(
        JsonObject obj,
        string bindingKey,
        MacroVersionFamily family,
        out MacroDataBinding binding)
    {
        if (obj.Count == 1
            && obj.TryGetPropertyValue(bindingKey, out var pathNode)
            && pathNode is JsonValue jv
            && jv.GetValueKind() == JsonValueKind.String)
        {
            binding = new MacroDataBinding(jv.GetValue<string>(), family);
            return true;
        }

        binding = null!;
        return false;
    }

    private static bool TryCoerceFunctionCall(
        JsonObject obj,
        string callKey,
        MacroVersionFamily family,
        out MacroFunctionCall call)
    {
        if (obj.TryGetPropertyValue(callKey, out var callNode)
            && callNode is JsonValue jv
            && jv.GetValueKind() == JsonValueKind.String)
        {
            JsonObject? args = null;
            if (obj.TryGetPropertyValue("args", out var argsNode) && argsNode is not null)
            {
                if (argsNode is not JsonObject argsObj)
                {
                    throw new A2uiValidationError($"FunctionCall '{jv.GetValue<string>()}' expects 'args' to be an object.");
                }
                args = (JsonObject)argsObj.DeepClone();
            }

            string? returnType = null;
            if (obj.TryGetPropertyValue("returnType", out var rtNode) && rtNode is JsonValue rtJv && rtJv.GetValueKind() == JsonValueKind.String)
            {
                returnType = rtJv.GetValue<string>();
            }

            string? catalogId = null;
            if (obj.TryGetPropertyValue("catalogId", out var cidNode) && cidNode is JsonValue cidJv && cidJv.GetValueKind() == JsonValueKind.String)
            {
                catalogId = cidJv.GetValue<string>();
            }

            call = new MacroFunctionCall(jv.GetValue<string>(), args, returnType, catalogId, family);
            return true;
        }

        call = null!;
        return false;
    }

    private static MacroAction CoerceAction(
        JsonObject obj,
        bool useV10,
        MacroVersionFamily family,
        string paramName,
        string macroName)
    {
        var callKey = useV10 ? "@call" : "call";
        var hasFc = obj.ContainsKey("functionCall") || obj.ContainsKey("function_call");
        var hasEvent = obj.ContainsKey("event");

        // 1. Abbreviated {"event": "name", "userMessage": ..., "context": ...}
        if (hasEvent && !hasFc && obj["event"] is JsonValue evJv && evJv.GetValueKind() == JsonValueKind.String)
        {
            var eventPayload = new JsonObject { ["name"] = evJv.GetValue<string>() };
            foreach (var (k, v) in obj)
            {
                if (k != "event" && v is not null)
                {
                    eventPayload[k] = v.DeepClone();
                }
            }
            return new MacroAction(Event: ParseActionEvent(eventPayload, family, paramName, macroName), ProtocolFamily: family);
        }

        // 2. Bare action body: {"@call": ...} / {"call": ...} or {"name": ..., "context": ...}
        if (!hasEvent && !hasFc)
        {
            if (obj.ContainsKey(callKey))
            {
                if (!TryCoerceFunctionCall(obj, callKey, family, out var bareFc))
                {
                    throw new A2uiValidationError(
                        $"Parameter '{paramName}' of macro '{macroName}' has an invalid functionCall action.");
                }
                return new MacroAction(FunctionCall: bareFc, ProtocolFamily: family);
            }

            return new MacroAction(Event: ParseActionEvent(obj, family, paramName, macroName), ProtocolFamily: family);
        }

        // 3. Canonical wire form: {"event": {...}} or {"functionCall": {...}}
        if (hasEvent && obj["event"] is JsonObject evObj)
        {
            return new MacroAction(Event: ParseActionEvent(evObj, family, paramName, macroName), ProtocolFamily: family);
        }

        var fcNode = obj["functionCall"] ?? obj["function_call"];
        if (fcNode is JsonObject fcObj && TryCoerceFunctionCall(fcObj, callKey, family, out var wireFc))
        {
            return new MacroAction(FunctionCall: wireFc, ProtocolFamily: family);
        }

        throw new A2uiValidationError(
            $"Parameter '{paramName}' of macro '{macroName}' has an invalid Action object.");
    }

    private static MacroActionEvent ParseActionEvent(
        JsonObject obj,
        MacroVersionFamily family,
        string paramName,
        string macroName)
    {
        if (obj["name"] is not JsonValue nameVal || nameVal.GetValueKind() != JsonValueKind.String || string.IsNullOrEmpty(nameVal.GetValue<string>()))
        {
            throw new A2uiValidationError(
                $"Parameter '{paramName}' of macro '{macroName}' Action event requires a non-empty string 'name'.");
        }

        JsonObject? context = null;
        if (obj.TryGetPropertyValue("context", out var ctxNode) && ctxNode is not null)
        {
            if (ctxNode is not JsonObject ctxObj)
            {
                throw new A2uiValidationError(
                    $"Parameter '{paramName}' of macro '{macroName}' Action event 'context' must be an object.");
            }
            context = (JsonObject)ctxObj.DeepClone();
        }

        string? userMessage = null;
        if (obj.TryGetPropertyValue("userMessage", out var umNode) && umNode is not null)
        {
            if (umNode is not JsonValue umJv || umJv.GetValueKind() != JsonValueKind.String)
            {
                throw new A2uiValidationError(
                    $"Parameter '{paramName}' of macro '{macroName}' Action event 'userMessage' must be a string.");
            }
            userMessage = umJv.GetValue<string>();
        }

        return new MacroActionEvent(nameVal.GetValue<string>(), context, userMessage, family);
    }

    private static JsonObject CoerceCheckRule(JsonObject obj, string paramName, string macroName)
    {
        if (!obj.ContainsKey("condition") || !obj.ContainsKey("message"))
        {
            throw new A2uiValidationError(
                $"Parameter '{paramName}' of macro '{macroName}' CheckRule requires 'condition' and 'message'.");
        }
        return (JsonObject)obj.DeepClone();
    }
}
