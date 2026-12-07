using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Transformers.Macros;

/// <summary>Runtime execution context passed into a <see cref="MacroDefinition"/>'s expand callback.</summary>
public sealed class MacroContext
{
    private readonly Dictionary<string, object?> _arguments;

    /// <summary>Initializes a new <see cref="MacroContext"/> for a single macro expansion.</summary>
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

    /// <summary>Gets the name of the macro being expanded.</summary>
    public string MacroName { get; }
    /// <summary>Gets the explicit component ID of the macro invocation, if provided.</summary>
    public string? InstanceId { get; }
    /// <summary>Gets the protocol version string of the enclosing message or surface.</summary>
    public string? ProtocolVersion { get; }
    /// <summary>Gets a value indicating whether the expansion targets A2UI v1.0.</summary>
    public bool IsV10 { get; }
    /// <summary>Gets the resolved protocol version family for the current expansion.</summary>
    public MacroVersionFamily VersionFamily => IsV10 ? MacroVersionFamily.V10 : MacroVersionFamily.V09;
    /// <summary>Gets the coerced argument values supplied to the macro.</summary>
    public IReadOnlyDictionary<string, object?> Arguments => _arguments;

    /// <summary>Attempts to retrieve a non-null macro argument by <paramref name="name"/>.</summary>
    public bool TryGet(string name, out object? value) =>
        _arguments.TryGetValue(name, out value) && value is not null;

    /// <summary>Gets a macro argument value by <paramref name="name"/>, or <paramref name="defaultValue"/> if absent or null.</summary>
    public object? Get(string name, object? defaultValue = null) =>
        _arguments.TryGetValue(name, out var value) && value is not null ? value : defaultValue;

    /// <summary>Gets a required string parameter value, or returns <paramref name="defaultValue"/> when omitted.</summary>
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

    /// <summary>Gets an optional string parameter value, returning <c>null</c> when omitted or null.</summary>
    public string? GetOptionalString(string name) =>
        _arguments.TryGetValue(name, out var value) && value is not null ? GetString(name) : null;

    /// <summary>Gets a required 64-bit integer parameter value, or returns <paramref name="defaultValue"/> when omitted.</summary>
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

    /// <summary>Gets a required 32-bit integer parameter value, or returns <paramref name="defaultValue"/> when omitted.</summary>
    public int GetInt(string name, int? defaultValue = null) =>
        checked((int)GetInt64(name, defaultValue));

    /// <summary>Gets a required floating-point parameter value, or returns <paramref name="defaultValue"/> when omitted.</summary>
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

    /// <summary>Gets an optional floating-point parameter value, returning <c>null</c> when omitted or null.</summary>
    public double? GetOptionalDouble(string name) =>
        _arguments.TryGetValue(name, out var value) && value is not null ? GetDouble(name) : null;

    /// <summary>Gets a required boolean parameter value, or returns <paramref name="defaultValue"/> when omitted.</summary>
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

    /// <summary>Gets a required child component reference parameter.</summary>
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

    /// <summary>Gets a required list of child <see cref="MacroNode"/> instances.</summary>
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

    /// <summary>Gets a required <c>ChildList</c> argument as either <see cref="IReadOnlyList{MacroNode}"/> or <see cref="MacroDynamicChildList"/>.</summary>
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

    /// <summary>Gets a required <see cref="MacroAction"/> argument.</summary>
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

    /// <summary>Gets an optional <see cref="MacroAction"/> argument, returning <c>null</c> when omitted.</summary>
    public MacroAction? GetOptionalAction(string name) =>
        _arguments.TryGetValue(name, out var value) && value is not null ? GetAction(name) : null;

    /// <summary>Gets a cloned array of check rule objects for parameter <paramref name="name"/>, or <c>null</c> if absent.</summary>
    public JsonArray? GetCheckRules(string name) =>
        _arguments.TryGetValue(name, out var value) && value is JsonArray arr ? (JsonArray)arr.DeepClone() : null;

    /// <summary>Gets a cloned accessibility metadata object for parameter <paramref name="name"/>, or <c>null</c> if absent.</summary>
    public JsonObject? GetAccessibility(string name) =>
        _arguments.TryGetValue(name, out var value) && value is JsonObject obj ? (JsonObject)obj.DeepClone() : null;

    /// <summary>Gets an optional list of strings for parameter <paramref name="name"/>, or <c>null</c> if absent.</summary>
    public IReadOnlyList<string>? GetOptionalStringList(string name) =>
        _arguments.TryGetValue(name, out var value) && value is IReadOnlyList<string> list ? list : null;

    /// <summary>Formats a primitive parameter value using invariant culture or lowercase booleans.</summary>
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
