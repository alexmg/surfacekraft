using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Builder;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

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
                if (parameter.Kind == MacroParameterKind.Enum && BuilderSerializer.TryGetStrictDouble(rawValue, out var d))
                {
                    ValidateEnumIfNeeded(d, parameter, macroName);
                    return d;
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects a string, got {rawValue.GetValueKind()}.");
            }

            case MacroParameterKind.Integer:
            {
                if (BuilderSerializer.TryGetStrictInt64(rawValue, out var l))
                {
                    return l;
                }
                if (BuilderSerializer.TryGetStrictDouble(rawValue, out var d) && Math.Floor(d) == d && d >= long.MinValue && d <= long.MaxValue)
                {
                    return (long)d;
                }
                throw new A2uiValidationError(
                    $"Parameter '{parameter.Name}' of macro '{macroName}' expects an integer, got {rawValue.GetValueKind()}.");
            }

            case MacroParameterKind.Number:
            {
                if (BuilderSerializer.TryGetStrictDouble(rawValue, out var d))
                {
                    return d;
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
                if (BuilderSerializer.TryGetStrictInt64(rawValue, out var l))
                {
                    return l;
                }
                if (BuilderSerializer.TryGetStrictDouble(rawValue, out var d))
                {
                    return d;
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
                        result.Add((JsonNode)CoerceCheckRule(obj, parameter.Name, macroName));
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
