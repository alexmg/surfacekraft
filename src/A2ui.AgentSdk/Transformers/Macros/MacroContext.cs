using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using A2ui.AgentSdk.Exceptions;

namespace A2ui.AgentSdk.Transformers.Macros;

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
