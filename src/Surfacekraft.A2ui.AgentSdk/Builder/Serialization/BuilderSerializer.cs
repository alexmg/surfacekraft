using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Builder;

internal static class BuilderSerializer
{
    private static readonly ConcurrentDictionary<Type, ModelTypeInfo> TypeCache = new();
    private static readonly ConcurrentDictionary<Type, Func<JsonNode?, BuilderValidationOptions, object>> ValueParsers = new();
    private static readonly ConcurrentDictionary<string, Func<string, Type?>> ComponentResolvers = new(StringComparer.Ordinal);

    static BuilderSerializer()
    {
        ComponentResolvers[typeof(V09.BasicCatalogV09).Namespace!] = V09.BasicCatalogV09.TryGetComponentType;
        ComponentResolvers[typeof(V10.BasicCatalogV10).Namespace!] = V10.BasicCatalogV10.TryGetComponentType;
    }

    internal static void RegisterComponentResolver(string namespacePrefix, Func<string, Type?> resolver)
    {
        ComponentResolvers[namespacePrefix] = resolver;
    }

    internal static JsonObject SerializeModel(BuilderBaseModel model, FlattenContext? context)
    {
        var typeInfo = GetTypeInfo(model.GetType());
        var result = new JsonObject();

        foreach (var prop in typeInfo.Properties)
        {
            var rawValue = prop.Property.GetValue(model);
            if (rawValue is null)
            {
                continue;
            }

            if (model is ICustomPropertySerializer custom &&
                custom.TrySerializeProperty(prop.WireName, rawValue, context, out var customNode))
            {
                if (customNode is not null)
                {
                    result[prop.WireName] = customNode;
                }
                continue;
            }

            var serialized = ComponentTreeFlattener.SerializeValue(rawValue, context);
            if (serialized is not null)
            {
                result[prop.WireName] = serialized;
            }
        }

        return result;
    }

    internal static void ScanModel(BuilderBaseModel model, FlattenContext context)
    {
        var typeInfo = GetTypeInfo(model.GetType());
        foreach (var prop in typeInfo.Properties)
        {
            var rawValue = prop.Property.GetValue(model);
            if (rawValue is not null)
            {
                ComponentTreeFlattener.ScanValue(rawValue, context);
            }
        }
    }

    internal static BuilderBaseModel DeserializeModel(
        Type modelType,
        JsonObject json,
        BuilderValidationOptions options,
        Type? enclosingModelType = null)
    {
        ArgumentNullException.ThrowIfNull(json);

        var typeInfo = GetTypeInfo(modelType);
        var instance = CreateInstance(modelType);
        var assignedProps = new HashSet<PropertyMeta>();
        var matchedWireKeys = new Dictionary<PropertyMeta, string>();

        foreach (var (key, node) in json)
        {
            if (string.Equals(key, "component", StringComparison.Ordinal) &&
                instance is ComponentBuilderNode compNode)
            {
                if (node is not JsonValue jv || jv.GetValueKind() != JsonValueKind.String)
                {
                    throw new A2uiValidationError(
                        $"Expected string for 'component' on {modelType.Name}.");
                }

                var wireComponent = jv.GetValue<string>();
                if (!string.IsNullOrEmpty(compNode.Component) &&
                    !string.Equals(wireComponent, compNode.Component, StringComparison.Ordinal))
                {
                    throw new A2uiValidationError(
                        $"Component mismatch: expected '{compNode.Component}', got '{wireComponent}'.");
                }

                continue;
            }

            if (!typeInfo.KeyMap.TryGetValue(key, out var propMeta))
            {
                throw new A2uiValidationError(
                    $"Extra property '{key}' is not permitted on {modelType.Name} (extra_forbidden).");
            }

            if (matchedWireKeys.TryGetValue(propMeta, out var existingKey))
            {
                throw new A2uiValidationError(
                    $"Duplicate property '{key}' conflicts with '{existingKey}' on {modelType.Name}.");
            }

            matchedWireKeys[propMeta] = key;
            assignedProps.Add(propMeta);

            if (instance is ICustomPropertyDeserializer custom &&
                custom.TryDeserializeProperty(key, propMeta.WireName, node, options))
            {
                continue;
            }

            var converted = ConvertJsonNode(node, propMeta.Property.PropertyType, options, modelType, key);
            if (!propMeta.Property.CanWrite)
            {
                throw new A2uiValidationError(
                    $"Property '{propMeta.Property.Name}' on {modelType.Name} is read-only.");
            }

            try
            {
                propMeta.Property.SetValue(instance, converted);
            }
            catch (TargetInvocationException tie) when (tie.InnerException is not null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(tie.InnerException).Throw();
                throw;
            }
        }

        // Check required properties.
        foreach (var prop in typeInfo.Properties)
        {
            if (prop.Required && !assignedProps.Contains(prop))
            {
                throw new A2uiValidationError(
                    $"Missing required property '{prop.WireName}' on {modelType.Name}.");
            }
        }

        instance.Validate();
        return instance;
    }

    internal static object? ConvertJsonNode(
        JsonNode? node,
        Type targetType,
        BuilderValidationOptions options,
        Type? enclosingModelType,
        string propertyName)
    {
        var underlying = Nullable.GetUnderlyingType(targetType);
        var isNullable = underlying is not null || !targetType.IsValueType;
        var effectiveType = underlying ?? targetType;

        if (node is null)
        {
            if (isNullable)
            {
                return null;
            }

            throw new A2uiValidationError(
                $"Property '{propertyName}' cannot be null.");
        }

        if (TryConvertJsonOrObject(node, effectiveType, propertyName, out var jsonResult) ||
            TryConvertPrimitive(node, effectiveType, propertyName, out jsonResult) ||
            TryConvertBuilderOrEnum(node, effectiveType, options, enclosingModelType, propertyName, out jsonResult))
        {
            return jsonResult;
        }

        if (TryGetDictionaryValueType(effectiveType, out var dictValueType))
        {
            return ConvertDictionary(node, dictValueType, options, enclosingModelType, propertyName);
        }

        if (TryGetSequenceElementType(effectiveType, out var elemType))
        {
            return ConvertSequence(node, effectiveType, elemType, options, enclosingModelType, propertyName);
        }

        throw new A2uiValidationError(
            $"Unsupported target type '{effectiveType.Name}' for property '{propertyName}'.");
    }

    private static bool TryConvertJsonOrObject(
        JsonNode node,
        Type effectiveType,
        string propertyName,
        out object? result)
    {
        if (effectiveType == typeof(JsonNode) || effectiveType == typeof(object))
        {
            result = node.DeepClone();
            return true;
        }

        if (effectiveType == typeof(JsonObject))
        {
            result = node is JsonObject jo
                ? (JsonObject)jo.DeepClone()
                : throw new A2uiValidationError($"Expected JSON object for '{propertyName}'.");
            return true;
        }

        if (effectiveType == typeof(JsonArray))
        {
            result = node is JsonArray ja
                ? (JsonArray)ja.DeepClone()
                : throw new A2uiValidationError($"Expected JSON array for '{propertyName}'.");
            return true;
        }

        result = null;
        return false;
    }

    private static bool TryConvertPrimitive(
        JsonNode node,
        Type effectiveType,
        string propertyName,
        out object? result)
    {
        if (effectiveType == typeof(string))
        {
            result = TryGetStrictString(node, out var s)
                ? s
                : throw new A2uiValidationError($"Expected string for '{propertyName}'.");
            return true;
        }

        if (effectiveType == typeof(bool))
        {
            result = TryGetStrictBool(node, out var b)
                ? b
                : throw new A2uiValidationError($"Expected boolean for '{propertyName}'.");
            return true;
        }

        if (effectiveType == typeof(double))
        {
            result = TryGetStrictDouble(node, out var d)
                ? d
                : throw new A2uiValidationError($"Expected number for '{propertyName}'.");
            return true;
        }

        if (effectiveType == typeof(float))
        {
            result = TryGetStrictDouble(node, out var d)
                ? (float)d
                : throw new A2uiValidationError($"Expected number for '{propertyName}'.");
            return true;
        }

        if (effectiveType == typeof(int))
        {
            result = TryGetStrictInt64(node, out var lv) && lv is >= int.MinValue and <= int.MaxValue
                ? (int)lv
                : throw new A2uiValidationError($"Expected integer for '{propertyName}'.");
            return true;
        }

        if (effectiveType == typeof(long))
        {
            result = TryGetStrictInt64(node, out var lv)
                ? lv
                : throw new A2uiValidationError($"Expected integer for '{propertyName}'.");
            return true;
        }

        result = null;
        return false;
    }

    private static bool TryConvertBuilderOrEnum(
        JsonNode node,
        Type effectiveType,
        BuilderValidationOptions options,
        Type? enclosingModelType,
        string propertyName,
        out object? result)
    {
        if (OpenEnumParser.IsOpenEnumType(effectiveType))
        {
            result = TryGetStrictString(node, out var str)
                ? OpenEnumParser.Parse(effectiveType, str, options.AllowOpenEnums)
                : throw new A2uiValidationError($"Expected string enum value for '{propertyName}'.");
            return true;
        }

        if (typeof(IBuilderValue).IsAssignableFrom(effectiveType))
        {
            result = ParseBuilderValue(effectiveType, node, options);
            return true;
        }

        if (typeof(ComponentBuilderNode).IsAssignableFrom(effectiveType))
        {
            result = DeserializeComponentNode(node, effectiveType, options, enclosingModelType, propertyName);
            return true;
        }

        if (typeof(BuilderBaseModel).IsAssignableFrom(effectiveType))
        {
            if (node is not JsonObject modelObj)
            {
                throw new A2uiValidationError($"Expected JSON object for '{propertyName}' ({effectiveType.Name}).");
            }

            result = DeserializeModel(effectiveType, modelObj, options, enclosingModelType);
            return true;
        }

        result = null;
        return false;
    }

    private static System.Collections.IDictionary ConvertDictionary(
        JsonNode node,
        Type dictValueType,
        BuilderValidationOptions options,
        Type? enclosingModelType,
        string propertyName)
    {
        if (node is not JsonObject dictObj)
        {
            throw new A2uiValidationError($"Expected JSON object for '{propertyName}'.");
        }

        var dict = CreateStringDictionary(dictValueType);
        foreach (var (k, v) in dictObj)
        {
            dict[k] = ConvertJsonNode(v, dictValueType, options, enclosingModelType, $"{propertyName}.{k}");
        }

        return dict;
    }

    private static object ConvertSequence(
        JsonNode node,
        Type effectiveType,
        Type elemType,
        BuilderValidationOptions options,
        Type? enclosingModelType,
        string propertyName)
    {
        if (node is not JsonArray arr)
        {
            throw new A2uiValidationError($"Expected JSON array for '{propertyName}'.");
        }

        var list = CreateTypedList(elemType);
        for (var i = 0; i < arr.Count; i++)
        {
            list.Add(ConvertJsonNode(arr[i], elemType, options, enclosingModelType, $"{propertyName}[{i}]"));
        }

        return effectiveType.IsArray ? ConvertListToArray(elemType, list) : list;
    }

    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Common A2UI dictionary value types use static generic instantiations; MakeGenericType fallback is only for custom catalog property value types whose Dictionary<string, TValue> instantiation is already referenced on the declaring BuilderBaseModel property.")]
    private static System.Collections.IDictionary CreateStringDictionary(Type dictValueType)
    {
        if (dictValueType == typeof(object)) return new Dictionary<string, object?>(StringComparer.Ordinal);
        if (dictValueType == typeof(JsonNode)) return new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        if (dictValueType == typeof(string)) return new Dictionary<string, string>(StringComparer.Ordinal);
        if (dictValueType == typeof(V09.DynamicValue)) return new Dictionary<string, V09.DynamicValue>(StringComparer.Ordinal);
        if (dictValueType == typeof(V10.DynamicValue)) return new Dictionary<string, V10.DynamicValue>(StringComparer.Ordinal);

        var dictType = typeof(Dictionary<,>).MakeGenericType(typeof(string), dictValueType);
        return (System.Collections.IDictionary)Activator.CreateInstance(dictType, StringComparer.Ordinal)!;
    }

    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Common A2UI list element types use static generic instantiations; MakeGenericType fallback is only for custom catalog element types whose generic collection is already referenced on the declaring BuilderBaseModel property.")]
    private static System.Collections.IList CreateTypedList(Type elemType)
    {
        if (elemType == typeof(string)) return new List<string>();
        if (elemType == typeof(int)) return new List<int>();
        if (elemType == typeof(long)) return new List<long>();
        if (elemType == typeof(double)) return new List<double>();
        if (elemType == typeof(bool)) return new List<bool>();
        if (elemType == typeof(object)) return new List<object?>();
        if (elemType == typeof(JsonNode)) return new List<JsonNode?>();
        if (elemType == typeof(JsonObject)) return new List<JsonObject>();
        if (elemType == typeof(ComponentBuilderNode)) return new List<ComponentBuilderNode>();
        if (elemType == typeof(V09.CheckRule)) return new List<V09.CheckRule>();
        if (elemType == typeof(V10.CheckRule)) return new List<V10.CheckRule>();
        if (elemType == typeof(V09.TabItem)) return new List<V09.TabItem>();
        if (elemType == typeof(V10.TabItem)) return new List<V10.TabItem>();
        if (elemType == typeof(V09.ChoicePickerOption)) return new List<V09.ChoicePickerOption>();
        if (elemType == typeof(V10.ChoicePickerOption)) return new List<V10.ChoicePickerOption>();

        var listType = typeof(List<>).MakeGenericType(elemType);
        return (System.Collections.IList)Activator.CreateInstance(listType)!;
    }

    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Common array types use static allocations; Array.CreateInstance fallback is only used when the target property type effectiveType is already T[].")]
    private static Array ConvertListToArray(Type elemType, System.Collections.IList list)
    {
        if (elemType == typeof(string))
        {
            var res = new string[list.Count];
            list.CopyTo(res, 0);
            return res;
        }

        var typedArr = Array.CreateInstance(elemType, list.Count);
        list.CopyTo(typedArr, 0);
        return typedArr;
    }

    internal static ComponentBuilderNode DeserializeComponentNode(
        JsonNode node,
        Type targetType,
        BuilderValidationOptions options,
        Type? enclosingModelType,
        string propertyName)
    {
        if (node is JsonValue jv && jv.GetValueKind() == JsonValueKind.String)
        {
            return new ComponentRef(jv.GetValue<string>());
        }

        if (node is not JsonObject obj)
        {
            throw new A2uiValidationError(
                $"Expected component object or component ID string for '{propertyName}'.");
        }

        if (!targetType.IsAbstract)
        {
            return (ComponentBuilderNode)DeserializeModel(targetType, obj, options, enclosingModelType);
        }

        var compName = obj["component"] is JsonValue cv && cv.GetValueKind() == JsonValueKind.String
            ? cv.GetValue<string>()
            : null;
        if (string.IsNullOrEmpty(compName))
        {
            throw new A2uiValidationError($"Missing string 'component' discriminator on '{propertyName}'.");
        }

        if (options.ComponentResolver is not null)
        {
            var resolvedByOption = options.ComponentResolver(compName);
            if (resolvedByOption is not null)
            {
                return (ComponentBuilderNode)DeserializeModel(resolvedByOption, obj, options, enclosingModelType);
            }
        }

        var ns = enclosingModelType?.Namespace ?? targetType.Namespace ?? string.Empty;
        foreach (var (prefix, resolver) in ComponentResolvers)
        {
            if (ns.StartsWith(prefix, StringComparison.Ordinal))
            {
                var resolved = resolver(compName);
                if (resolved is not null)
                {
                    return (ComponentBuilderNode)DeserializeModel(resolved, obj, options, enclosingModelType);
                }
            }
        }

        throw new A2uiValidationError($"Unknown component type '{compName}' on '{propertyName}'.");
    }

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "valueType implements IBuilderValue, which carries DynamicallyAccessedMembers(PublicMethods | NonPublicMethods) preserving static FromJson.")]
    private static object ParseBuilderValue(Type valueType, JsonNode? node, BuilderValidationOptions options)
    {
        var parser = ValueParsers.GetOrAdd(valueType, static t =>
        {
            var method = t.GetMethod(
                "FromJson",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                binder: null,
                types: [typeof(JsonNode), typeof(BuilderValidationOptions)],
                modifiers: null);
            if (method is null)
            {
                throw new InvalidOperationException(
                    $"Builder value type '{t.FullName}' must define static FromJson(JsonNode?, BuilderValidationOptions).");
            }

            return (n, opts) =>
            {
                try
                {
                    return method.Invoke(null, [n, opts])!;
                }
                catch (TargetInvocationException tie) when (tie.InnerException is not null)
                {
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(tie.InnerException).Throw();
                    throw;
                }
            };
        });

        return parser(node, options);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = "modelType derives from BuilderBaseModel, which carries DynamicallyAccessedMembers(PublicConstructors | NonPublicConstructors | PublicProperties).")]
    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "modelType derives from BuilderBaseModel, which carries DynamicallyAccessedMembers(PublicConstructors | NonPublicConstructors | PublicProperties).")]
    private static BuilderBaseModel CreateInstance(Type modelType)
    {
        var ctor = modelType.GetConstructor(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            binder: null,
            types: Type.EmptyTypes,
            modifiers: null);

        if (ctor is not null)
        {
            return (BuilderBaseModel)ctor.Invoke(null);
        }

        return (BuilderBaseModel)RuntimeHelpers.GetUninitializedObject(modelType);
    }

    private static bool TryGetDictionaryValueType(Type type, out Type valueType)
    {
        if (type.IsGenericType)
        {
            var def = type.GetGenericTypeDefinition();
            if ((def == typeof(Dictionary<,>) ||
                 def == typeof(IDictionary<,>) ||
                 def == typeof(IReadOnlyDictionary<,>)) &&
                type.GetGenericArguments()[0] == typeof(string))
            {
                valueType = type.GetGenericArguments()[1];
                return true;
            }
        }

        valueType = null!;
        return false;
    }

    private static bool TryGetSequenceElementType(Type type, out Type elementType)
    {
        if (type == typeof(string))
        {
            elementType = null!;
            return false;
        }

        if (type.IsArray)
        {
            elementType = type.GetElementType()!;
            return true;
        }

        if (type.IsGenericType)
        {
            var def = type.GetGenericTypeDefinition();
            if (def == typeof(List<>) ||
                def == typeof(IList<>) ||
                def == typeof(IReadOnlyList<>) ||
                def == typeof(ICollection<>) ||
                def == typeof(IReadOnlyCollection<>) ||
                def == typeof(IEnumerable<>))
            {
                elementType = type.GetGenericArguments()[0];
                return true;
            }
        }

        elementType = null!;
        return false;
    }

    private static ModelTypeInfo GetTypeInfo(Type type) =>
        TypeCache.GetOrAdd(type, BuildTypeInfo);

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Every type in the BuilderBaseModel hierarchy has PublicProperties preserved via DynamicallyAccessedMembers on BuilderBaseModel.")]
    private static ModelTypeInfo BuildTypeInfo(Type type)
    {
        // Collect hierarchy from base to derived so base properties appear in deterministic order.
        var hierarchy = new List<Type>();
        for (var cur = type; cur is not null && cur != typeof(object); cur = cur.BaseType)
        {
            hierarchy.Add(cur);
        }
        hierarchy.Reverse();

        var propsByName = new Dictionary<string, PropertyInfo>(StringComparer.Ordinal);
        var orderedNames = new List<string>();

        foreach (var level in hierarchy)
        {
            var declared = level.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            foreach (var p in declared)
            {
                if (!p.CanRead || p.GetIndexParameters().Length > 0)
                {
                    continue;
                }

                if (p.GetCustomAttribute<BuilderIgnoreAttribute>() is not null ||
                    p.GetCustomAttribute<JsonIgnoreAttribute>() is not null)
                {
                    propsByName.Remove(p.Name);
                    continue;
                }

                if (!propsByName.ContainsKey(p.Name))
                {
                    orderedNames.Add(p.Name);
                }

                propsByName[p.Name] = p;
            }
        }

        var metas = new List<PropertyMeta>();
        var declarationIndex = 0;
        foreach (var name in orderedNames)
        {
            if (!propsByName.TryGetValue(name, out var prop))
            {
                continue;
            }

            // Re-check ignore on the most derived override.
            if (prop.GetCustomAttribute<BuilderIgnoreAttribute>(inherit: true) is not null ||
                prop.GetCustomAttribute<JsonIgnoreAttribute>(inherit: true) is not null)
            {
                continue;
            }

            var builderAttr = prop.GetCustomAttribute<BuilderPropertyAttribute>(inherit: true);
            var jsonAttr = prop.GetCustomAttribute<JsonPropertyNameAttribute>(inherit: true);
            var wireName = builderAttr?.WireName ?? jsonAttr?.Name ?? ToCamelCase(prop.Name);
            var isRequired = (builderAttr?.Required ?? false) ||
                             prop.GetCustomAttribute<RequiredMemberAttribute>() is not null;
            var order = builderAttr?.Order ?? 0;
            var aliases = builderAttr?.ValidationAliases ?? [];

            metas.Add(new PropertyMeta(
                prop,
                wireName,
                aliases,
                isRequired,
                order,
                declarationIndex++));
        }

        metas.Sort((a, b) =>
        {
            var cmp = a.Order.CompareTo(b.Order);
            return cmp != 0 ? cmp : a.DeclarationIndex.CompareTo(b.DeclarationIndex);
        });

        // Build deserialization key lookup: primary wire names ALWAYS win over validation aliases
        // (matching upstream v1.0 subclass disambiguation for metadata/catalogId/accessibility/extensions).
        var keyMap = new Dictionary<string, PropertyMeta>(StringComparer.Ordinal);
        foreach (var meta in metas)
        {
            keyMap[meta.WireName] = meta;
        }

        foreach (var meta in metas)
        {
            foreach (var alias in meta.ValidationAliases)
            {
                keyMap.TryAdd(alias, meta);
            }
        }

        return new ModelTypeInfo(metas, keyMap);
    }

    internal static bool TryGetStrictString(JsonNode? node, out string value)
    {
        if (node is JsonValue jv && jv.GetValueKind() == JsonValueKind.String)
        {
            value = jv.GetValue<string>();
            return true;
        }

        value = string.Empty;
        return false;
    }

    internal static bool TryGetStrictBool(JsonNode? node, out bool value)
    {
        if (node is JsonValue jv && jv.GetValueKind() is JsonValueKind.True or JsonValueKind.False)
        {
            value = jv.GetValue<bool>();
            return true;
        }

        value = false;
        return false;
    }

    internal static bool TryGetStrictInt64(JsonNode? node, out long value)
    {
        if (node is JsonValue jv && jv.GetValueKind() == JsonValueKind.Number)
        {
            if (jv.TryGetValue<long>(out value))
            {
                return true;
            }

            if (jv.TryGetValue<int>(out var i))
            {
                value = i;
                return true;
            }

            if (jv.TryGetValue<short>(out var s))
            {
                value = s;
                return true;
            }

            if (jv.TryGetValue<byte>(out var b))
            {
                value = b;
                return true;
            }

            if (jv.TryGetValue<JsonElement>(out var je) && je.TryGetInt64(out value))
            {
                return true;
            }
        }

        value = 0;
        return false;
    }

    internal static bool TryGetStrictDouble(JsonNode? node, out double value)
    {
        if (node is JsonValue jv && jv.GetValueKind() == JsonValueKind.Number)
        {
            if (jv.TryGetValue<double>(out value))
            {
                return true;
            }

            if (jv.TryGetValue<long>(out var l))
            {
                value = l;
                return true;
            }

            if (jv.TryGetValue<int>(out var i))
            {
                value = i;
                return true;
            }

            if (jv.TryGetValue<float>(out var f))
            {
                value = f;
                return true;
            }

            if (jv.TryGetValue<decimal>(out var m))
            {
                value = (double)m;
                return true;
            }

            if (jv.TryGetValue<JsonElement>(out var je) && je.TryGetDouble(out value))
            {
                return true;
            }
        }

        value = 0;
        return false;
    }

    private static string ToCamelCase(string name) =>
        string.IsNullOrEmpty(name) ? name : char.ToLowerInvariant(name[0]) + name[1..];

    private sealed record PropertyMeta(
        PropertyInfo Property,
        string WireName,
        string[] ValidationAliases,
        bool Required,
        int Order,
        int DeclarationIndex);

    private sealed record ModelTypeInfo(
        IReadOnlyList<PropertyMeta> Properties,
        IReadOnlyDictionary<string, PropertyMeta> KeyMap);
}
