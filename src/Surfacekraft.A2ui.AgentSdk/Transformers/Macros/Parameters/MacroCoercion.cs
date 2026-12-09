using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Builder;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>Coerces incoming wire <see cref="JsonNode"/> values to typed macro argument values.</summary>
internal static class MacroCoercion
{
    private readonly record struct CoercionContext(
        MacroParameter Parameter,
        bool UseV10,
        MacroVersionFamily Family,
        string MacroName)
    {
        public string BindingKey => UseV10 ? "@path" : "path";
        public string CallKey => UseV10 ? "@call" : "call";
        public string DclTemplateKey => UseV10 ? "componentId" : "template";

        public A2uiValidationError ValidationError(string expectation) =>
            new($"Parameter '{Parameter.Name}' of macro '{MacroName}' {expectation}");
    }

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
        var ctx = new CoercionContext(parameter, useV10, family, macroName);

        if (TryCoerceScalar(rawValue, ctx, out var scalar))
        {
            return scalar;
        }

        if (TryCoerceReferenceOrAction(rawValue, ctx, out var refOrAction))
        {
            return refOrAction;
        }

        if (TryCoerceDynamic(rawValue, ctx, out var dynamicVal))
        {
            return dynamicVal;
        }

        if (TryCoerceStructured(rawValue, ctx, out var structured))
        {
            return structured;
        }

        return CoerceAny(rawValue, ctx);
    }

    private static bool TryCoerceScalar(JsonNode rawValue, in CoercionContext ctx, out object result)
    {
        switch (ctx.Parameter.Kind)
        {
            case MacroParameterKind.String:
            case MacroParameterKind.Enum:
                result = CoerceStringOrEnum(rawValue, ctx);
                return true;

            case MacroParameterKind.Integer:
                result = CoerceInteger(rawValue, ctx);
                return true;

            case MacroParameterKind.Number:
                result = CoerceNumber(rawValue, ctx);
                return true;

            case MacroParameterKind.Boolean:
                result = CoerceBoolean(rawValue, ctx);
                return true;

            default:
                result = null!;
                return false;
        }
    }

    private static bool TryCoerceReferenceOrAction(JsonNode rawValue, in CoercionContext ctx, out object result)
    {
        switch (ctx.Parameter.Kind)
        {
            case MacroParameterKind.Component:
                result = CoerceComponentRef(rawValue, ctx);
                return true;

            case MacroParameterKind.ComponentList:
                result = rawValue is JsonArray compArr
                    ? CoerceComponentRefList(compArr, ctx.Parameter.Name, ctx.MacroName)
                    : throw ctx.ValidationError($"expects a list of component IDs, got {rawValue.GetValueKind()}.");
                return true;

            case MacroParameterKind.DynamicChildList:
                result = rawValue is JsonObject dclObj
                    ? CoerceDynamicChildList(dclObj, ctx.UseV10, ctx.Family, ctx.Parameter.Name, ctx.MacroName)
                    : throw ctx.ValidationError($"expects a DynamicChildList object, got {rawValue.GetValueKind()}.");
                return true;

            case MacroParameterKind.ChildList:
                result = CoerceChildList(rawValue, ctx);
                return true;

            case MacroParameterKind.Action:
                result = CoerceActionValue(rawValue, ctx);
                return true;

            default:
                result = null!;
                return false;
        }
    }

    private static bool TryCoerceDynamic(JsonNode rawValue, in CoercionContext ctx, out object result)
    {
        switch (ctx.Parameter.Kind)
        {
            case MacroParameterKind.DataBinding:
                result = rawValue is JsonObject dbObj && TryCoerceDataBinding(dbObj, ctx.BindingKey, ctx.Family, out var binding)
                    ? binding
                    : throw ctx.ValidationError($"expects a DataBinding with '{ctx.BindingKey}'.");
                return true;

            case MacroParameterKind.FunctionCall:
                result = rawValue is JsonObject fcObj && TryCoerceFunctionCall(fcObj, ctx.CallKey, ctx.Family, out var fc)
                    ? fc
                    : throw ctx.ValidationError($"expects a FunctionCall with '{ctx.CallKey}'.");
                return true;

            case MacroParameterKind.DynamicString:
                result = CoerceDynamicString(rawValue, ctx);
                return true;

            case MacroParameterKind.DynamicNumber:
                result = CoerceDynamicNumber(rawValue, ctx);
                return true;

            case MacroParameterKind.DynamicBoolean:
                result = CoerceDynamicBoolean(rawValue, ctx);
                return true;

            case MacroParameterKind.DynamicStringList:
                result = CoerceDynamicStringList(rawValue, ctx);
                return true;

            case MacroParameterKind.DynamicValue:
                result = CoerceDynamicValue(rawValue, ctx);
                return true;

            default:
                result = null!;
                return false;
        }
    }

    private static bool TryCoerceStructured(JsonNode rawValue, in CoercionContext ctx, out object result)
    {
        switch (ctx.Parameter.Kind)
        {
            case MacroParameterKind.CheckRule:
                result = rawValue is JsonObject crObj
                    ? CoerceCheckRule(crObj, ctx.Parameter.Name, ctx.MacroName)
                    : throw ctx.ValidationError("expects a CheckRule object.");
                return true;

            case MacroParameterKind.CheckRuleList:
                result = CoerceCheckRuleList(rawValue, ctx);
                return true;

            case MacroParameterKind.Accessibility:
                result = rawValue is JsonObject accObj
                    ? (JsonObject)accObj.DeepClone()
                    : throw ctx.ValidationError("expects an AccessibilityAttributes object.");
                return true;

            case MacroParameterKind.Extensions:
            case MacroParameterKind.Object:
                result = rawValue is JsonObject obj
                    ? (JsonObject)obj.DeepClone()
                    : throw ctx.ValidationError("expects an object.");
                return true;

            case MacroParameterKind.StringArray:
                result = rawValue is JsonArray strArr
                    ? CoerceStringArrayItems(strArr, ctx, "expects an array of strings.")
                    : throw ctx.ValidationError("expects a string array.");
                return true;

            case MacroParameterKind.Array:
                result = rawValue is JsonArray arr
                    ? (JsonArray)arr.DeepClone()
                    : throw ctx.ValidationError("expects an array.");
                return true;

            default:
                result = null!;
                return false;
        }
    }

    private static object CoerceStringOrEnum(JsonNode rawValue, in CoercionContext ctx)
    {
        if (TryGetString(rawValue, out var s))
        {
            ValidateEnumIfNeeded(s, ctx.Parameter, ctx.MacroName);
            return s;
        }

        if (ctx.Parameter.Kind == MacroParameterKind.Enum && BuilderSerializer.TryGetStrictDouble(rawValue, out var d))
        {
            ValidateEnumIfNeeded(d, ctx.Parameter, ctx.MacroName);
            return d;
        }

        throw ctx.ValidationError($"expects a string, got {rawValue.GetValueKind()}.");
    }

    private static long CoerceInteger(JsonNode rawValue, in CoercionContext ctx)
    {
        if (BuilderSerializer.TryGetStrictInt64(rawValue, out var l))
        {
            return l;
        }

        if (BuilderSerializer.TryGetStrictDouble(rawValue, out var d)
            && Math.Floor(d) == d
            && d >= long.MinValue
            && d <= long.MaxValue)
        {
            return (long)d;
        }

        throw ctx.ValidationError($"expects an integer, got {rawValue.GetValueKind()}.");
    }

    private static double CoerceNumber(JsonNode rawValue, in CoercionContext ctx)
    {
        if (BuilderSerializer.TryGetStrictDouble(rawValue, out var d))
        {
            return d;
        }

        throw ctx.ValidationError($"expects a number, got {rawValue.GetValueKind()}.");
    }

    private static bool CoerceBoolean(JsonNode rawValue, in CoercionContext ctx)
    {
        if (TryGetBoolean(rawValue, out var b))
        {
            return b;
        }

        throw ctx.ValidationError($"expects a boolean, got {rawValue.GetValueKind()}.");
    }

    private static MacroComponentRef CoerceComponentRef(JsonNode rawValue, in CoercionContext ctx)
    {
        if (!TryGetString(rawValue, out var id))
        {
            throw ctx.ValidationError($"expects a component ID string, got {rawValue.GetValueKind()}.");
        }

        if (string.IsNullOrEmpty(id))
        {
            throw ctx.ValidationError("expects a non-empty component ID.");
        }

        return new MacroComponentRef(id);
    }

    private static object CoerceChildList(JsonNode rawValue, in CoercionContext ctx)
    {
        if (rawValue is JsonArray arr)
        {
            return CoerceComponentRefList(arr, ctx.Parameter.Name, ctx.MacroName);
        }

        if (rawValue is JsonObject obj && (obj.ContainsKey("componentId") || obj.ContainsKey("template")))
        {
            return CoerceDynamicChildList(obj, ctx.UseV10, ctx.Family, ctx.Parameter.Name, ctx.MacroName);
        }

        throw ctx.ValidationError($"expects a ChildList (array or template object), got {rawValue.GetValueKind()}.");
    }

    private static MacroAction CoerceActionValue(JsonNode rawValue, in CoercionContext ctx)
    {
        if (TryGetString(rawValue, out var eventName))
        {
            return MacroAction.FromEvent(eventName, family: ctx.Family);
        }

        if (rawValue is JsonObject obj)
        {
            return CoerceAction(obj, ctx.UseV10, ctx.Family, ctx.Parameter.Name, ctx.MacroName);
        }

        throw ctx.ValidationError($"expects an Action, got {rawValue.GetValueKind()}.");
    }

    private static object CoerceDynamicString(JsonNode rawValue, in CoercionContext ctx)
    {
        if (TryGetString(rawValue, out var s))
        {
            return s;
        }

        if (TryCoerceBindingOrCall(rawValue, ctx, out var dynamicObj))
        {
            return dynamicObj;
        }

        throw ctx.ValidationError("expects a DynamicString.");
    }

    private static object CoerceDynamicNumber(JsonNode rawValue, in CoercionContext ctx)
    {
        if (BuilderSerializer.TryGetStrictInt64(rawValue, out var l))
        {
            return l;
        }

        if (BuilderSerializer.TryGetStrictDouble(rawValue, out var d))
        {
            return d;
        }

        if (TryCoerceBindingOrCall(rawValue, ctx, out var dynamicObj))
        {
            return dynamicObj;
        }

        throw ctx.ValidationError("expects a DynamicNumber.");
    }

    private static object CoerceDynamicBoolean(JsonNode rawValue, in CoercionContext ctx)
    {
        if (TryGetBoolean(rawValue, out var b))
        {
            return b;
        }

        if (TryCoerceBindingOrCall(rawValue, ctx, out var dynamicObj))
        {
            return dynamicObj;
        }

        throw ctx.ValidationError("expects a DynamicBoolean.");
    }

    private static object CoerceDynamicStringList(JsonNode rawValue, in CoercionContext ctx)
    {
        if (rawValue is JsonArray arr)
        {
            return CoerceStringArrayItems(arr, ctx, "expects a list of strings.");
        }

        if (TryCoerceBindingOrCall(rawValue, ctx, out var dynamicObj))
        {
            return dynamicObj;
        }

        throw ctx.ValidationError("expects a DynamicStringList.");
    }

    private static object CoerceDynamicValue(JsonNode rawValue, in CoercionContext ctx)
    {
        if (TryCoerceBindingOrCall(rawValue, ctx, out var dynamicObj))
        {
            return dynamicObj;
        }

        // In v1.0 plain {"path": ...} and {"call": ...} remain untouched LiteralObject values.
        return rawValue.DeepClone();
    }

    private static JsonArray CoerceCheckRuleList(JsonNode rawValue, in CoercionContext ctx)
    {
        if (rawValue is not JsonArray arr)
        {
            throw ctx.ValidationError("expects a CheckRule array.");
        }

        var result = new JsonArray();
        foreach (var item in arr)
        {
            if (item is not JsonObject obj)
            {
                throw ctx.ValidationError("expects CheckRule objects.");
            }
            result.Add((JsonNode)CoerceCheckRule(obj, ctx.Parameter.Name, ctx.MacroName));
        }

        return result;
    }

    private static object CoerceAny(JsonNode rawValue, in CoercionContext ctx)
    {
        if (rawValue is JsonObject obj)
        {
            if (TryCoerceImplicitDynamicChildList(obj, ctx, out var dcl))
            {
                return dcl;
            }
            if (TryCoerceBindingOrCall(obj, ctx, out var dynamicObj))
            {
                return dynamicObj;
            }
        }

        return rawValue.DeepClone();
    }

    private static bool TryCoerceImplicitDynamicChildList(
        JsonObject obj,
        in CoercionContext ctx,
        out MacroDynamicChildList result)
    {
        if (obj.Count == 2
            && obj.TryGetPropertyValue("path", out var pathNode)
            && obj.TryGetPropertyValue(ctx.DclTemplateKey, out var tmplNode)
            && TryGetNonEmptyString(pathNode, out var path)
            && TryGetNonEmptyString(tmplNode, out var templateId))
        {
            result = new MacroDynamicChildList(path, new MacroComponentRef(templateId), ctx.Family);
            return true;
        }

        result = null!;
        return false;
    }

    private static bool TryCoerceBindingOrCall(JsonNode rawValue, in CoercionContext ctx, out object result)
    {
        if (rawValue is JsonObject obj)
        {
            if (TryCoerceDataBinding(obj, ctx.BindingKey, ctx.Family, out var db))
            {
                result = db;
                return true;
            }

            if (TryCoerceFunctionCall(obj, ctx.CallKey, ctx.Family, out var fc))
            {
                result = fc;
                return true;
            }
        }

        result = null!;
        return false;
    }

    private static List<string> CoerceStringArrayItems(JsonArray arr, in CoercionContext ctx, string itemError)
    {
        var list = new List<string>(arr.Count);
        foreach (var item in arr)
        {
            if (!TryGetString(item, out var s))
            {
                throw ctx.ValidationError(itemError);
            }
            list.Add(s);
        }

        return list;
    }

    private static bool TryGetString(JsonNode? node, out string value)
    {
        if (node is JsonValue jv && jv.GetValueKind() == JsonValueKind.String)
        {
            value = jv.GetValue<string>();
            return true;
        }

        value = null!;
        return false;
    }

    private static bool TryGetNonEmptyString(JsonNode? node, out string value) =>
        TryGetString(node, out value) && !string.IsNullOrEmpty(value);

    private static bool TryGetBoolean(JsonNode? node, out bool value)
    {
        if (node is JsonValue jv && jv.GetValueKind() is JsonValueKind.True or JsonValueKind.False)
        {
            value = jv.GetValue<bool>();
            return true;
        }

        value = false;
        return false;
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
