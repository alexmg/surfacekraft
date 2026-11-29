using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Transformers.Macros;

/// <summary>Optional attribute for defining an A2UI macro via a C# method.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class A2uiMacroAttribute : Attribute
{
    public A2uiMacroAttribute(string? name = null, string? description = null)
    {
        Name = name;
        Description = description;
    }

    public string? Name { get; set; }
    public string? Description { get; set; }
}

/// <summary>Runtime execution context passed into a <see cref="MacroDefinition"/>'s expand callback.</summary>
public sealed class MacroContext
{
    private readonly Dictionary<string, object?> _arguments;

    public MacroContext(
        string macroName,
        string? instanceId,
        IReadOnlyDictionary<string, object?> arguments,
        string? protocolVersion,
        bool isV10)
    {
        MacroName = macroName;
        InstanceId = instanceId;
        _arguments = new Dictionary<string, object?>(arguments, StringComparer.Ordinal);
        ProtocolVersion = protocolVersion;
        IsV10 = isV10;
    }

    public string MacroName { get; }
    public string? InstanceId { get; }
    public string? ProtocolVersion { get; }
    public bool IsV10 { get; }
    public MacroVersionFamily VersionFamily => IsV10 ? MacroVersionFamily.V10 : MacroVersionFamily.V09;
    public IReadOnlyDictionary<string, object?> Arguments => _arguments;

    public bool TryGet(string name, out object? value) =>
        _arguments.TryGetValue(name, out value) && value is not null;

    public object? Get(string name, object? defaultValue = null) =>
        _arguments.TryGetValue(name, out var value) && value is not null ? value : defaultValue;

    public string GetString(string name, string? defaultValue = null)
    {
        if (!_arguments.TryGetValue(name, out var value) || value is null)
        {
            if (defaultValue is not null)
            {
                return defaultValue;
            }
            throw new A2uiValidationError($"Missing required string parameter '{name}' for macro '{MacroName}'.");
        }

        return value switch
        {
            string s => s,
            JsonValue jv when jv.GetValueKind() == JsonValueKind.String => jv.GetValue<string>(),
            _ => throw new A2uiValidationError($"Parameter '{name}' of macro '{MacroName}' is not a string."),
        };
    }

    public string? GetOptionalString(string name) =>
        _arguments.TryGetValue(name, out var value) && value is not null ? GetString(name) : null;

    public long GetInt64(string name, long? defaultValue = null)
    {
        if (!_arguments.TryGetValue(name, out var value) || value is null)
        {
            if (defaultValue.HasValue)
            {
                return defaultValue.Value;
            }
            throw new A2uiValidationError($"Missing required integer parameter '{name}' for macro '{MacroName}'.");
        }

        return value switch
        {
            long l => l,
            int i => i,
            JsonValue jv when jv.GetValueKind() == JsonValueKind.Number && jv.TryGetValue<long>(out var l) => l,
            _ => throw new A2uiValidationError($"Parameter '{name}' of macro '{MacroName}' is not an integer."),
        };
    }

    public int GetInt(string name, int? defaultValue = null) =>
        checked((int)GetInt64(name, defaultValue));

    public double GetDouble(string name, double? defaultValue = null)
    {
        if (!_arguments.TryGetValue(name, out var value) || value is null)
        {
            if (defaultValue.HasValue)
            {
                return defaultValue.Value;
            }
            throw new A2uiValidationError($"Missing required number parameter '{name}' for macro '{MacroName}'.");
        }

        return value switch
        {
            double d => d,
            float f => f,
            long l => l,
            int i => i,
            decimal m => (double)m,
            JsonValue jv when jv.GetValueKind() == JsonValueKind.Number && jv.TryGetValue<double>(out var d) => d,
            _ => throw new A2uiValidationError($"Parameter '{name}' of macro '{MacroName}' is not a number."),
        };
    }

    public double? GetOptionalDouble(string name) =>
        _arguments.TryGetValue(name, out var value) && value is not null ? GetDouble(name) : null;

    public bool GetBool(string name, bool? defaultValue = null)
    {
        if (!_arguments.TryGetValue(name, out var value) || value is null)
        {
            if (defaultValue.HasValue)
            {
                return defaultValue.Value;
            }
            throw new A2uiValidationError($"Missing required boolean parameter '{name}' for macro '{MacroName}'.");
        }

        return value switch
        {
            bool b => b,
            JsonValue jv when jv.GetValueKind() is JsonValueKind.True or JsonValueKind.False => jv.GetValue<bool>(),
            _ => throw new A2uiValidationError($"Parameter '{name}' of macro '{MacroName}' is not a boolean."),
        };
    }

    public MacroComponentRef GetChild(string name)
    {
        if (!_arguments.TryGetValue(name, out var value) || value is null)
        {
            throw new A2uiValidationError($"Missing required component slot '{name}' for macro '{MacroName}'.");
        }

        return value switch
        {
            MacroComponentRef r => r,
            string id => new MacroComponentRef(id),
            _ => throw new A2uiValidationError($"Parameter '{name}' of macro '{MacroName}' is not a component reference."),
        };
    }

    public IReadOnlyList<MacroNode> GetChildren(string name)
    {
        if (!_arguments.TryGetValue(name, out var value) || value is null)
        {
            throw new A2uiValidationError($"Missing required component list '{name}' for macro '{MacroName}'.");
        }

        if (value is IReadOnlyList<MacroNode> nodes)
        {
            return nodes;
        }

        throw new A2uiValidationError($"Parameter '{name}' of macro '{MacroName}' is not a component list.");
    }

    public object GetChildList(string name)
    {
        if (!_arguments.TryGetValue(name, out var value) || value is null)
        {
            throw new A2uiValidationError($"Missing required ChildList '{name}' for macro '{MacroName}'.");
        }

        if (value is IReadOnlyList<MacroNode> or MacroDynamicChildList)
        {
            return value;
        }

        throw new A2uiValidationError($"Parameter '{name}' of macro '{MacroName}' is not a ChildList.");
    }

    public MacroAction GetAction(string name)
    {
        if (!_arguments.TryGetValue(name, out var value) || value is null)
        {
            throw new A2uiValidationError($"Missing required Action '{name}' for macro '{MacroName}'.");
        }

        if (value is MacroAction action)
        {
            return action;
        }

        throw new A2uiValidationError($"Parameter '{name}' of macro '{MacroName}' is not an Action.");
    }

    public MacroAction? GetOptionalAction(string name) =>
        _arguments.TryGetValue(name, out var value) && value is not null ? GetAction(name) : null;

    public JsonArray? GetCheckRules(string name) =>
        _arguments.TryGetValue(name, out var value) && value is JsonArray arr ? (JsonArray)arr.DeepClone() : null;

    public JsonObject? GetAccessibility(string name) =>
        _arguments.TryGetValue(name, out var value) && value is JsonObject obj ? (JsonObject)obj.DeepClone() : null;

    public IReadOnlyList<string>? GetOptionalStringList(string name) =>
        _arguments.TryGetValue(name, out var value) && value is IReadOnlyList<string> list ? list : null;

    public string FormatPrimitive(string name)
    {
        if (!_arguments.TryGetValue(name, out var value) || value is null)
        {
            return string.Empty;
        }

        return value switch
        {
            bool b => b ? "true" : "false",
            string s => s,
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty,
        };
    }
}

/// <summary>
/// Defines a server-side A2UI component macro: its schema signature, optional protocol family,
/// and expansion callback returning a <see cref="MacroNode"/> subtree.
/// </summary>
public sealed class MacroDefinition
{
    private readonly Dictionary<string, MacroParameter> _parameterMap;

    public MacroDefinition(
        string name,
        Func<MacroContext, MacroNode> expand,
        IEnumerable<MacroParameter>? parameters = null,
        string? description = null,
        MacroVersionFamily? targetVersion = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(expand);

        Name = name;
        Expand = expand;
        Description = description;
        Parameters = parameters?.ToList() ?? [];
        _parameterMap = new Dictionary<string, MacroParameter>(StringComparer.Ordinal);
        var detectedVersions = new HashSet<MacroVersionFamily>();
        if (targetVersion.HasValue)
        {
            detectedVersions.Add(targetVersion.Value);
        }

        foreach (var param in Parameters)
        {
            _parameterMap[param.Name] = param;
            if (param.ProtocolFamily.HasValue)
            {
                detectedVersions.Add(param.ProtocolFamily.Value);
            }
            if (param.Kind == MacroParameterKind.Extensions)
            {
                detectedVersions.Add(MacroVersionFamily.V10);
            }
        }

        if (detectedVersions.Count > 1)
        {
            throw new MacroProtocolError($"Macro '{name}' mixes A2UI v0.9 and v1.0 protocol types.");
        }

        TargetVersion = detectedVersions.Count == 1 ? detectedVersions.First() : null;
        if (TargetVersion == MacroVersionFamily.V10)
        {
            MacroProtocolHelpers.ValidateV10MacroName(Name);
        }
    }

    public string Name { get; }
    public string? Description { get; }
    public IReadOnlyList<MacroParameter> Parameters { get; }
    public IReadOnlyDictionary<string, MacroParameter> ParameterMap => _parameterMap;
    public IReadOnlySet<string> ParameterNames => _parameterMap.Keys.ToHashSet(StringComparer.Ordinal);
    public MacroVersionFamily? TargetVersion { get; }
    public bool IsV10 => TargetVersion == MacroVersionFamily.V10;
    public Func<MacroContext, MacroNode> Expand { get; }

    /// <summary>Generates the JSON Schema component definition for this macro.</summary>
    public JsonObject ToJsonSchema(
        string refPrefix = MacroParameter.DefaultCommonRefPrefix,
        bool includeComponentConst = false,
        bool? useV10 = null)
    {
        var effectiveV10 = useV10 ?? IsV10;
        var props = new JsonObject();
        var required = new JsonArray();

        if (includeComponentConst)
        {
            props["component"] = new JsonObject { ["const"] = Name };
            required.Add((JsonNode)"component");
        }

        foreach (var param in Parameters)
        {
            props[param.Name] = param.ToJsonSchema(refPrefix, effectiveV10);
            if (param.Required)
            {
                required.Add((JsonNode)param.Name);
            }
        }

        var schema = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = props,
        };

        if (required.Count > 0)
        {
            schema["required"] = required;
        }

        if (!string.IsNullOrEmpty(Description))
        {
            schema["description"] = Description;
        }

        return schema;
    }

    /// <summary>
    /// Creates a <see cref="MacroDefinition"/> from a C# method (optionally decorated with <see cref="A2uiMacroAttribute"/>).
    /// </summary>
    public static MacroDefinition FromMethod(
        MethodInfo method,
        object? target = null,
        string? name = null,
        string? description = null,
        MacroVersionFamily? targetVersion = null)
    {
        ArgumentNullException.ThrowIfNull(method);
        var attr = method.GetCustomAttribute<A2uiMacroAttribute>();
        var macroName = name ?? attr?.Name ?? method.Name;
        var macroDesc = description ?? attr?.Description;

        var methodParams = method.GetParameters();
        var macroParams = new List<MacroParameter>(methodParams.Length);
        foreach (var p in methodParams)
        {
            var kind = InferParameterKind(p.ParameterType);
            var required = !p.HasDefaultValue && !IsNullable(p);
            macroParams.Add(new MacroParameter(
                Name: p.Name ?? throw new ArgumentException("Method parameters must be named."),
                Kind: kind,
                Required: required,
                DefaultValue: p.HasDefaultValue ? p.DefaultValue : null));
        }

        return new MacroDefinition(
            name: macroName,
            parameters: macroParams,
            description: macroDesc,
            targetVersion: targetVersion,
            expand: ctx =>
            {
                var invokeArgs = new object?[methodParams.Length];
                for (var i = 0; i < methodParams.Length; i++)
                {
                    var p = methodParams[i];
                    var pName = p.Name!;
                    if (ctx.Arguments.TryGetValue(pName, out var val) && val is not null)
                    {
                        invokeArgs[i] = ConvertClrArgument(val, p.ParameterType);
                    }
                    else if (p.HasDefaultValue)
                    {
                        invokeArgs[i] = p.DefaultValue;
                    }
                    else
                    {
                        invokeArgs[i] = null;
                    }
                }

                try
                {
                    var result = method.Invoke(target, invokeArgs);
                    if (result is not MacroNode node)
                    {
                        throw new A2uiValidationError(
                            $"Macro '{macroName}' must return a MacroNode, got {result?.GetType().Name ?? "null"}.");
                    }
                    return node;
                }
                catch (TargetInvocationException tie) when (tie.InnerException is not null)
                {
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(tie.InnerException).Throw();
                    throw;
                }
            });
    }

    public static MacroDefinition FromDelegate(
        Delegate handler,
        string? name = null,
        string? description = null,
        MacroVersionFamily? targetVersion = null)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return FromMethod(handler.Method, handler.Target, name, description, targetVersion);
    }

    private static bool IsNullable(ParameterInfo parameter)
    {
        if (Nullable.GetUnderlyingType(parameter.ParameterType) is not null)
        {
            return true;
        }
        var ctx = new NullabilityInfoContext();
        return ctx.Create(parameter).ReadState == NullabilityState.Nullable;
    }

    private static MacroParameterKind InferParameterKind(Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        if (underlying == typeof(string)) return MacroParameterKind.String;
        if (underlying == typeof(int) || underlying == typeof(long)) return MacroParameterKind.Integer;
        if (underlying == typeof(double) || underlying == typeof(float) || underlying == typeof(decimal)) return MacroParameterKind.Number;
        if (underlying == typeof(bool)) return MacroParameterKind.Boolean;
        if (underlying == typeof(MacroComponentRef) || underlying == typeof(MacroNode)) return MacroParameterKind.Component;
        if (underlying == typeof(MacroDynamicChildList)) return MacroParameterKind.DynamicChildList;
        if (underlying == typeof(MacroAction)) return MacroParameterKind.Action;
        if (underlying == typeof(MacroDataBinding)) return MacroParameterKind.DataBinding;
        if (underlying == typeof(MacroFunctionCall)) return MacroParameterKind.FunctionCall;
        if (underlying == typeof(IReadOnlyList<MacroNode>) || underlying == typeof(List<MacroNode>)) return MacroParameterKind.ComponentList;
        if (underlying == typeof(IReadOnlyList<string>) || underlying == typeof(List<string>)) return MacroParameterKind.StringArray;
        if (underlying == typeof(JsonObject)) return MacroParameterKind.Object;
        if (underlying == typeof(JsonArray)) return MacroParameterKind.Array;
        return MacroParameterKind.Any;
    }

    private static object? ConvertClrArgument(object value, Type targetType)
    {
        var underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (underlying.IsInstanceOfType(value))
        {
            return value;
        }
        if (underlying == typeof(int) && value is long l) return checked((int)l);
        if (underlying == typeof(float) && value is double d) return (float)d;
        if (underlying == typeof(decimal) && value is double d2) return (decimal)d2;
        if (underlying == typeof(double) && value is long l2) return (double)l2;
        return value;
    }
}
