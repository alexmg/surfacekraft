using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Lightweight JSON Schema Draft 2020-12 validator for A2UI component, function, and theme payloads.
/// </summary>
internal static class JsonSchemaEvaluator
{
    public static IReadOnlyList<A2uiErrorDetail> Validate(
        JsonNode? instance,
        JsonObject schema,
        JsonObject rootSchema,
        string pathPrefix,
        bool allowUnknownExtra = false)
    {
        var errors = new List<A2uiErrorDetail>();
        var evaluatedProps = new HashSet<string>(StringComparer.Ordinal);
        ValidateNode(instance, schema, rootSchema, pathPrefix, allowUnknownExtra, errors, evaluatedProps, new HashSet<string>(StringComparer.Ordinal));
        if (errors.Count == 0 && instance is not null)
        {
            ApplyDefaults(instance, schema, rootSchema, new HashSet<string>(StringComparer.Ordinal));
        }

        return errors;
    }

    private static void ApplyDefaults(
        JsonNode? instance,
        JsonObject schema,
        JsonObject rootSchema,
        HashSet<string> visitedRefs)
    {
        if (instance is null)
        {
            return;
        }

        if (schema["$ref"] is JsonValue refVal && refVal.TryGetValue<string>(out var refStr))
        {
            if (visitedRefs.Add(refStr))
            {
                var target = ResolveRef(rootSchema, refStr);
                if (target is not null)
                {
                    ApplyDefaults(instance, target, rootSchema, visitedRefs);
                }

                visitedRefs.Remove(refStr);
            }
        }

        if (schema["allOf"] is JsonArray allOfArr)
        {
            foreach (var sub in allOfArr)
            {
                if (sub is JsonObject subObj)
                {
                    ApplyDefaults(instance, subObj, rootSchema, visitedRefs);
                }
            }
        }

        if (instance is JsonObject obj && schema["properties"] is JsonObject propsSchema)
        {
            foreach (var kv in propsSchema)
            {
                if (kv.Value is not JsonObject propSubSchema)
                {
                    continue;
                }

                if (!obj.ContainsKey(kv.Key))
                {
                    if (propSubSchema.TryGetPropertyValue("default", out var defaultNode))
                    {
                        obj[kv.Key] = defaultNode?.DeepClone();
                    }
                    else if (propSubSchema["$ref"] is JsonValue propRefVal &&
                             propRefVal.TryGetValue<string>(out var propRefStr) &&
                             ResolveRef(rootSchema, propRefStr) is { } targetPropSchema &&
                             targetPropSchema.TryGetPropertyValue("default", out var refDefaultNode))
                    {
                        obj[kv.Key] = refDefaultNode?.DeepClone();
                    }
                }
                else if (obj[kv.Key] is not null)
                {
                    ApplyDefaults(obj[kv.Key], propSubSchema, rootSchema, visitedRefs);
                }
            }
        }
        else if (instance is JsonArray arr && schema["items"] is JsonObject itemSchema)
        {
            for (var i = 0; i < arr.Count; i++)
            {
                ApplyDefaults(arr[i], itemSchema, rootSchema, visitedRefs);
            }
        }
    }

    private static bool ValidateNode(
        JsonNode? instance,
        JsonObject schema,
        JsonObject rootSchema,
        string path,
        bool allowUnknownExtra,
        List<A2uiErrorDetail> errors,
        HashSet<string>? parentEvaluatedProps,
        HashSet<string> visitedRefs)
    {
        var startErrorCount = errors.Count;
        var localEvaluatedProps = new HashSet<string>(StringComparer.Ordinal);

        if (schema["$ref"] is JsonValue refVal && refVal.TryGetValue<string>(out var refStr))
        {
            var refKey = $"{path}::{refStr}";
            if (visitedRefs.Add(refKey))
            {
                var target = ResolveRef(rootSchema, refStr);
                if (target is not null)
                {
                    ValidateNode(instance, target, rootSchema, path, allowUnknownExtra, errors, localEvaluatedProps, visitedRefs);
                }
                else
                {
                    errors.Add(new A2uiErrorDetail(path, "invalid_reference", $"Unresolvable reference '{refStr}'."));
                }

                visitedRefs.Remove(refKey);
            }

            if (schema.Count == 1)
            {
                if (parentEvaluatedProps is not null)
                {
                    foreach (var p in localEvaluatedProps)
                    {
                        parentEvaluatedProps.Add(p);
                    }
                }

                return errors.Count == startErrorCount;
            }
        }

        if (schema.TryGetPropertyValue("const", out var constNode))
        {
            if (!JsonNode.DeepEquals(instance, constNode))
            {
                var expStr = constNode?.ToJsonString() ?? "null";
                errors.Add(new A2uiErrorDetail(path, "invalid_value", $"'{expStr}' was expected"));
                return false;
            }
        }

        if (schema["enum"] is JsonArray enumArr)
        {
            var matched = enumArr.Any(e => JsonNode.DeepEquals(instance, e));
            if (!matched)
            {
                errors.Add(new A2uiErrorDetail(path, "type_mismatch", $"'{instance?.ToJsonString() ?? "null"}' is not one of [{string.Join(", ", enumArr.Select(e => e?.ToJsonString() ?? "null"))}]"));
                return false;
            }
        }

        if (schema["type"] is JsonNode typeNode)
        {
            if (!MatchesType(instance, typeNode, out var expectedTypeDesc))
            {
                errors.Add(new A2uiErrorDetail(path, "type_mismatch", $"'{instance?.ToJsonString() ?? "null"}' is not of type '{expectedTypeDesc}'"));
                return false;
            }
        }

        if (schema["not"] is JsonObject notSchema)
        {
            var tempErrors = new List<A2uiErrorDetail>();
            if (ValidateNode(instance, notSchema, rootSchema, path, allowUnknownExtra, tempErrors, null, new HashSet<string>(visitedRefs, StringComparer.Ordinal)))
            {
                errors.Add(new A2uiErrorDetail(path, "invalid_value", "Value matched excluded 'not' schema."));
                return false;
            }
        }

        if (schema["allOf"] is JsonArray allOfArr)
        {
            foreach (var sub in allOfArr)
            {
                if (sub is JsonObject subObj)
                {
                    ValidateNode(instance, subObj, rootSchema, path, allowUnknownExtra, errors, localEvaluatedProps, visitedRefs);
                }
            }
        }

        if (schema["anyOf"] is JsonArray anyOfArr)
        {
            var anyPassed = false;
            List<A2uiErrorDetail>? bestBranchErrors = null;
            foreach (var sub in anyOfArr)
            {
                if (sub is not JsonObject subObj)
                {
                    continue;
                }

                var branchErrors = new List<A2uiErrorDetail>();
                var branchProps = new HashSet<string>(StringComparer.Ordinal);
                if (ValidateNode(instance, subObj, rootSchema, path, allowUnknownExtra, branchErrors, branchProps, new HashSet<string>(visitedRefs, StringComparer.Ordinal)))
                {
                    anyPassed = true;
                    foreach (var p in branchProps)
                    {
                        localEvaluatedProps.Add(p);
                    }
                }
                else if (bestBranchErrors is null || IsBetterFailureBranch(branchErrors, bestBranchErrors, path))
                {
                    bestBranchErrors = branchErrors;
                }
            }

            if (!anyPassed)
            {
                if (bestBranchErrors is { Count: > 0 })
                {
                    errors.AddRange(bestBranchErrors);
                }
                else
                {
                    errors.Add(new A2uiErrorDetail(path, "invalid_value", "Value did not match any branch of 'anyOf'."));
                }
            }
        }

        if (schema["oneOf"] is JsonArray oneOfArr)
        {
            var passedCount = 0;
            List<A2uiErrorDetail>? bestBranchErrors = null;
            foreach (var sub in oneOfArr)
            {
                if (sub is not JsonObject subObj)
                {
                    continue;
                }

                var branchErrors = new List<A2uiErrorDetail>();
                var branchProps = new HashSet<string>(StringComparer.Ordinal);
                if (ValidateNode(instance, subObj, rootSchema, path, allowUnknownExtra, branchErrors, branchProps, new HashSet<string>(visitedRefs, StringComparer.Ordinal)))
                {
                    passedCount++;
                    foreach (var p in branchProps)
                    {
                        localEvaluatedProps.Add(p);
                    }
                }
                else if (bestBranchErrors is null || IsBetterFailureBranch(branchErrors, bestBranchErrors, path))
                {
                    bestBranchErrors = branchErrors;
                }
            }

            if (passedCount == 0)
            {
                if (bestBranchErrors is { Count: > 0 } && (oneOfArr.Count == 1 || !IsShallowTypeMismatch(bestBranchErrors, path)))
                {
                    errors.AddRange(bestBranchErrors);
                }
                else
                {
                    var expectedTypes = ExtractUnionExpectedTypes(oneOfArr, rootSchema);
                    if (expectedTypes is not null)
                    {
                        errors.Add(new A2uiErrorDetail(path, "type_mismatch", $"'{instance?.ToJsonString() ?? "null"}' is not of type {expectedTypes}"));
                    }
                    else if (bestBranchErrors is { Count: > 0 })
                    {
                        errors.AddRange(bestBranchErrors);
                    }
                    else
                    {
                        errors.Add(new A2uiErrorDetail(path, "invalid_value", "Value did not match any branch of 'oneOf'."));
                    }
                }
            }
        }

        if (instance is JsonValue val && val.TryGetValue<string>(out var strVal))
        {
            if (schema["pattern"] is JsonValue patVal && patVal.TryGetValue<string>(out var pattern))
            {
                if (!Regex.IsMatch(strVal, pattern))
                {
                    errors.Add(new A2uiErrorDetail(path, "type_mismatch", $"'{strVal}' does not match '{pattern}'"));
                }
            }

            if (schema["minLength"] is JsonValue minLenVal && TryGetInt(minLenVal, out var minLen) && strVal.Length < minLen)
            {
                errors.Add(new A2uiErrorDetail(path, "invalid_value", $"'{strVal}' is too short (minLength {minLen})"));
            }

            if (schema["maxLength"] is JsonValue maxLenVal && TryGetInt(maxLenVal, out var maxLen) && strVal.Length > maxLen)
            {
                errors.Add(new A2uiErrorDetail(path, "invalid_value", $"'{strVal}' is too long (maxLength {maxLen})"));
            }
        }
        else if (instance is JsonValue numVal && TryGetDouble(numVal, out var dVal))
        {
            if (schema["minimum"] is JsonValue minVal && TryGetDouble(minVal, out var min) && dVal < min)
            {
                errors.Add(new A2uiErrorDetail(path, "invalid_value", $"{dVal} is less than the minimum of {min}"));
            }

            if (schema["maximum"] is JsonValue maxVal && TryGetDouble(maxVal, out var max) && dVal > max)
            {
                errors.Add(new A2uiErrorDetail(path, "invalid_value", $"{dVal} is greater than the maximum of {max}"));
            }

            if (schema["exclusiveMinimum"] is JsonValue exMinVal && TryGetDouble(exMinVal, out var exMin) && dVal <= exMin)
            {
                errors.Add(new A2uiErrorDetail(path, "invalid_value", $"{dVal} is less than or equal to the exclusiveMinimum of {exMin}"));
            }

            if (schema["exclusiveMaximum"] is JsonValue exMaxVal && TryGetDouble(exMaxVal, out var exMax) && dVal >= exMax)
            {
                errors.Add(new A2uiErrorDetail(path, "invalid_value", $"{dVal} is greater than or equal to the exclusiveMaximum of {exMax}"));
            }
        }
        else if (instance is JsonArray arr)
        {
            if (schema["minItems"] is JsonValue minItemsVal && TryGetInt(minItemsVal, out var minItems) && arr.Count < minItems)
            {
                errors.Add(new A2uiErrorDetail(path, "invalid_value", $"Array has too few items (minItems {minItems})"));
            }

            if (schema["maxItems"] is JsonValue maxItemsVal && TryGetInt(maxItemsVal, out var maxItems) && arr.Count > maxItems)
            {
                errors.Add(new A2uiErrorDetail(path, "invalid_value", $"Array has too many items (maxItems {maxItems})"));
            }

            if (schema["items"] is JsonObject itemSchema)
            {
                for (var i = 0; i < arr.Count; i++)
                {
                    var itemPath = string.IsNullOrEmpty(path) ? i.ToString() : $"{path}.{i}";
                    ValidateNode(arr[i], itemSchema, rootSchema, itemPath, allowUnknownExtra, errors, null, visitedRefs);
                }
            }
        }
        else if (instance is JsonObject obj)
        {
            if (schema["minProperties"] is JsonValue minPropsVal && TryGetInt(minPropsVal, out var minProps) && obj.Count < minProps)
            {
                errors.Add(new A2uiErrorDetail(path, "missing_field", $"Object does not have enough properties (minProperties {minProps})"));
            }

            if (schema["maxProperties"] is JsonValue maxPropsVal && TryGetInt(maxPropsVal, out var maxProps) && obj.Count > maxProps)
            {
                errors.Add(new A2uiErrorDetail(path, "invalid_value", $"Object has too many properties (maxProperties {maxProps})"));
            }

            if (schema["required"] is JsonArray reqArr)
            {
                foreach (var reqNode in reqArr)
                {
                    if (reqNode is JsonValue rv && rv.TryGetValue<string>(out var reqProp))
                    {
                        if (!obj.ContainsKey(reqProp))
                        {
                            errors.Add(new A2uiErrorDetail(path, "missing_field", $"'{reqProp}' is a required property"));
                        }
                    }
                }
            }

            if (schema["properties"] is JsonObject propsSchema)
            {
                foreach (var kv in propsSchema)
                {
                    localEvaluatedProps.Add(kv.Key);
                    if (obj.TryGetPropertyValue(kv.Key, out var propVal) && kv.Value is JsonObject propSubSchema)
                    {
                        var propPath = string.IsNullOrEmpty(path) ? kv.Key : $"{path}.{kv.Key}";
                        ValidateNode(propVal, propSubSchema, rootSchema, propPath, allowUnknownExtra, errors, null, visitedRefs);
                    }
                }
            }

            var hasPatternProps = false;
            if (schema["patternProperties"] is JsonObject patternProps)
            {
                hasPatternProps = true;
                foreach (var kv in obj)
                {
                    foreach (var patKv in patternProps)
                    {
                        if (Regex.IsMatch(kv.Key, patKv.Key))
                        {
                            localEvaluatedProps.Add(kv.Key);
                            if (patKv.Value is JsonObject patSubSchema)
                            {
                                var propPath = string.IsNullOrEmpty(path) ? kv.Key : $"{path}.{kv.Key}";
                                ValidateNode(kv.Value, patSubSchema, rootSchema, propPath, allowUnknownExtra, errors, null, visitedRefs);
                            }
                        }
                    }
                }
            }

            if (schema["propertyNames"] is JsonObject propNamesSchema)
            {
                foreach (var kv in obj)
                {
                    ValidateNode(JsonValue.Create(kv.Key), propNamesSchema, rootSchema, path, allowUnknownExtra, errors, null, visitedRefs);
                }
            }

            CheckAdditionalOrUnevaluatedProperties(
                obj,
                schema,
                rootSchema,
                path,
                allowUnknownExtra,
                hasPatternProps,
                localEvaluatedProps,
                errors,
                visitedRefs);
        }

        if (parentEvaluatedProps is not null)
        {
            foreach (var p in localEvaluatedProps)
            {
                parentEvaluatedProps.Add(p);
            }
        }

        return errors.Count == startErrorCount;
    }

    private static void CheckAdditionalOrUnevaluatedProperties(
        JsonObject obj,
        JsonObject schema,
        JsonObject rootSchema,
        string path,
        bool allowUnknownExtra,
        bool hasPatternProps,
        HashSet<string> localEvaluatedProps,
        List<A2uiErrorDetail> errors,
        HashSet<string> visitedRefs)
    {
        foreach (var keyword in new[] { "additionalProperties", "unevaluatedProperties" })
        {
            if (!schema.TryGetPropertyValue(keyword, out var closureNode) || closureNode is null)
            {
                continue;
            }

            if (closureNode is JsonValue cv && cv.TryGetValue<bool>(out var allow))
            {
                if (!allow)
                {
                    if (allowUnknownExtra && !hasPatternProps)
                    {
                        continue;
                    }

                    var unexpected = obj
                        .Select(kv => kv.Key)
                        .Where(k => !localEvaluatedProps.Contains(k))
                        .ToList();
                    foreach (var extraKey in unexpected)
                    {
                        errors.Add(new A2uiErrorDetail(
                            path,
                            "extra_field",
                            $"Additional properties are not allowed ('{extraKey}' was unexpected)"));
                    }
                }
                else
                {
                    foreach (var kv in obj)
                    {
                        localEvaluatedProps.Add(kv.Key);
                    }
                }
            }
            else if (closureNode is JsonObject closureSchema)
            {
                foreach (var kv in obj)
                {
                    if (!localEvaluatedProps.Contains(kv.Key))
                    {
                        localEvaluatedProps.Add(kv.Key);
                        var propPath = string.IsNullOrEmpty(path) ? kv.Key : $"{path}.{kv.Key}";
                        ValidateNode(kv.Value, closureSchema, rootSchema, propPath, allowUnknownExtra, errors, null, visitedRefs);
                    }
                }
            }
        }
    }

    private static bool IsShallowTypeMismatch(List<A2uiErrorDetail> branchErrors, string unionPath) =>
        branchErrors.Count > 0 &&
        branchErrors.All(e => string.Equals(e.Path, unionPath, StringComparison.Ordinal) &&
                              string.Equals(e.Code, "type_mismatch", StringComparison.Ordinal));

    private static int MaxRelativeDepth(List<A2uiErrorDetail> branchErrors, string unionPath)
    {
        var max = 0;
        foreach (var err in branchErrors)
        {
            if (err.Path.Length > unionPath.Length)
            {
                var rel = err.Path.Length - unionPath.Length;
                if (rel > max)
                {
                    max = rel;
                }
            }
        }

        return max;
    }

    private static bool IsBetterFailureBranch(
        List<A2uiErrorDetail> candidate,
        List<A2uiErrorDetail> currentBest,
        string unionPath)
    {
        var candidateShallow = IsShallowTypeMismatch(candidate, unionPath);
        var bestShallow = IsShallowTypeMismatch(currentBest, unionPath);
        if (candidateShallow != bestShallow)
        {
            return !candidateShallow;
        }

        var candidateDepth = MaxRelativeDepth(candidate, unionPath);
        var bestDepth = MaxRelativeDepth(currentBest, unionPath);
        if (candidateDepth != bestDepth)
        {
            return candidateDepth > bestDepth;
        }

        return candidate.Count < currentBest.Count;
    }

    private static string? ExtractUnionExpectedTypes(JsonArray oneOfArr, JsonObject rootSchema)
    {
        var types = new List<string>();
        foreach (var item in oneOfArr)
        {
            if (item is not JsonObject itemObj)
            {
                continue;
            }

            var target = itemObj;
            if (itemObj["$ref"] is JsonValue rv && rv.TryGetValue<string>(out var refStr))
            {
                target = ResolveRef(rootSchema, refStr) ?? itemObj;
            }

            if (target["type"] is JsonValue tv && tv.TryGetValue<string>(out var tStr))
            {
                if (!types.Contains(tStr, StringComparer.Ordinal))
                {
                    types.Add(tStr);
                }
            }
        }

        return types.Count > 0 ? string.Join(" or ", types.Select(t => $"'{t}'")) : null;
    }

    internal static JsonObject? ResolveRef(JsonObject rootSchema, string reference)
    {
        var pointer = reference;
        if (!pointer.StartsWith('#'))
        {
            var idx = pointer.IndexOf('#');
            if (idx < 0)
            {
                return null;
            }

            pointer = pointer[idx..];
        }

        if (!pointer.StartsWith("#/", StringComparison.Ordinal))
        {
            return null;
        }

        JsonNode? current = rootSchema;
        foreach (var rawToken in pointer[2..].Split('/'))
        {
            var token = rawToken.Replace("~1", "/").Replace("~0", "~");
            if (current is JsonObject obj)
            {
                if (!obj.TryGetPropertyValue(token, out current))
                {
                    return null;
                }
            }
            else if (current is JsonArray arr && int.TryParse(token, out var idx) && idx >= 0 && idx < arr.Count)
            {
                current = arr[idx];
            }
            else
            {
                return null;
            }
        }

        return current as JsonObject;
    }

    private static bool MatchesType(JsonNode? instance, JsonNode typeNode, out string expectedDesc)
    {
        if (typeNode is JsonValue tv && tv.TryGetValue<string>(out var expectedType))
        {
            expectedDesc = expectedType;
            return MatchesSingleType(instance, expectedType);
        }

        if (typeNode is JsonArray typeArr)
        {
            var types = typeArr
                .OfType<JsonValue>()
                .Select(v => v.TryGetValue<string>(out var s) ? s : null)
                .Where(s => s is not null)
                .Cast<string>()
                .ToList();
            expectedDesc = string.Join(", ", types);
            return types.Any(t => MatchesSingleType(instance, t));
        }

        expectedDesc = "valid value";
        return true;
    }

    private static bool MatchesSingleType(JsonNode? instance, string expectedType)
    {
        if (instance is null)
        {
            return expectedType == "null";
        }

        return expectedType switch
        {
            "null" => false,
            "string" => instance is JsonValue v && v.GetValueKind() == System.Text.Json.JsonValueKind.String,
            "boolean" => instance is JsonValue v && v.GetValueKind() is System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False,
            "integer" => instance is JsonValue v && v.GetValueKind() == System.Text.Json.JsonValueKind.Number && IsIntegerValue(v),
            "number" => instance is JsonValue v && v.GetValueKind() == System.Text.Json.JsonValueKind.Number,
            "object" => instance is JsonObject,
            "array" => instance is JsonArray,
            _ => true,
        };
    }

    private static bool IsIntegerValue(JsonValue val)
    {
        if (val.TryGetValue<long>(out _))
        {
            return true;
        }

        if (val.TryGetValue<double>(out var d))
        {
            return Math.Abs(d - Math.Truncate(d)) < double.Epsilon;
        }

        return false;
    }

    private static bool TryGetInt(JsonValue val, out int result)
    {
        if (val.TryGetValue<int>(out result))
        {
            return true;
        }

        if (val.TryGetValue<long>(out var l))
        {
            result = (int)l;
            return true;
        }

        result = 0;
        return false;
    }

    private static bool TryGetDouble(JsonValue val, out double result)
    {
        if (val.TryGetValue<double>(out result))
        {
            return true;
        }

        if (val.TryGetValue<long>(out var l))
        {
            result = l;
            return true;
        }

        if (val.TryGetValue<decimal>(out var dec))
        {
            result = (double)dec;
            return true;
        }

        result = 0;
        return false;
    }
}
