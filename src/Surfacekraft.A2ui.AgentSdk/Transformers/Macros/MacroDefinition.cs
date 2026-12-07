using System.Reflection;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>
/// Defines a server-side A2UI component macro: its schema signature, optional protocol family,
/// and expansion callback returning a <see cref="MacroNode"/> subtree.
/// </summary>
public sealed class MacroDefinition
{
    private readonly Dictionary<string, MacroParameter> _parameterMap;

    /// <summary>Initializes a new <see cref="MacroDefinition"/> with its name, expansion callback, and schema metadata.</summary>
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

    /// <summary>Gets the macro component type name.</summary>
    public string Name { get; }
    /// <summary>Gets the optional human-readable description emitted into JSON Schema.</summary>
    public string? Description { get; }
    /// <summary>Gets the ordered list of macro parameters.</summary>
    public IReadOnlyList<MacroParameter> Parameters { get; }
    /// <summary>Gets a lookup dictionary of parameters keyed by parameter name.</summary>
    public IReadOnlyDictionary<string, MacroParameter> ParameterMap => _parameterMap;
    /// <summary>Gets the set of all defined parameter names.</summary>
    public IReadOnlySet<string> ParameterNames => _parameterMap.Keys.ToHashSet(StringComparer.Ordinal);
    /// <summary>Gets the inferred or explicit A2UI protocol family required by this macro, if any.</summary>
    public MacroVersionFamily? TargetVersion { get; }
    /// <summary>Gets a value indicating whether this macro targets A2UI v1.0.</summary>
    public bool IsV10 => TargetVersion == MacroVersionFamily.V10;
    /// <summary>Gets the callback invoked to expand a macro invocation into a <see cref="MacroNode"/> subtree.</summary>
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

    /// <summary>Creates a <see cref="MacroDefinition"/> from a delegate handler.</summary>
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
