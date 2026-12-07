
namespace Surfacekraft.A2ui.SourceGenerator.Parsing;

internal sealed class JsonVal
{
    public static readonly JsonVal Null = new(JsonValKind.Null, null, null, null);
    public static readonly JsonVal True = new(JsonValKind.Boolean, true, null, null);
    public static readonly JsonVal False = new(JsonValKind.Boolean, false, null, null);

    private readonly object? _primitive;
    private readonly List<JsonVal>? _array;
    private readonly List<KeyValuePair<string, JsonVal>>? _objectEntries;
    private readonly Dictionary<string, JsonVal>? _objectMap;

    private JsonVal(
        JsonValKind kind,
        object? primitive,
        List<JsonVal>? array,
        List<KeyValuePair<string, JsonVal>>? objectEntries)
    {
        Kind = kind;
        _primitive = primitive;
        _array = array;
        _objectEntries = objectEntries;
        if (objectEntries is not null)
        {
            _objectMap = new Dictionary<string, JsonVal>(objectEntries.Count, StringComparer.Ordinal);
            foreach (var kv in objectEntries)
            {
                _objectMap[kv.Key] = kv.Value;
            }
        }
    }

    public JsonValKind Kind { get; }

    public string? AsString() => Kind == JsonValKind.String ? (string?)_primitive : null;

    public bool? AsBoolean() => Kind == JsonValKind.Boolean ? (bool?)_primitive : null;

    public string? AsNumberText() => Kind == JsonValKind.Number ? (string?)_primitive : null;

    public IReadOnlyList<JsonVal>? AsArray() => _array;

    public IReadOnlyList<KeyValuePair<string, JsonVal>>? AsObjectEntries() => _objectEntries;

    public bool TryGetProperty(string name, out JsonVal value)
    {
        if (_objectMap is not null && _objectMap.TryGetValue(name, out value!))
        {
            return true;
        }

        value = Null;
        return false;
    }

    public JsonVal? GetPropertyOrNull(string name) =>
        _objectMap is not null && _objectMap.TryGetValue(name, out var value) ? value : null;

    public string? GetStringProperty(string name) =>
        GetPropertyOrNull(name)?.AsString();

    public bool HasProperty(string name) =>
        _objectMap is not null && _objectMap.ContainsKey(name);

    public string ToDisplayString() => Kind switch
    {
        JsonValKind.Null => "null",
        JsonValKind.Boolean => (bool)_primitive! ? "true" : "false",
        JsonValKind.Number => (string)_primitive!,
        JsonValKind.String => "\"" + (string)_primitive! + "\"",
        JsonValKind.Array => "[...]",
        JsonValKind.Object => "{...}",
        _ => string.Empty,
    };

    public static JsonVal CreateString(string value) => new(JsonValKind.String, value, null, null);
    public static JsonVal CreateNumber(string rawText) => new(JsonValKind.Number, rawText, null, null);
    public static JsonVal CreateArray(List<JsonVal> items) => new(JsonValKind.Array, null, items, null);
    public static JsonVal CreateObject(List<KeyValuePair<string, JsonVal>> entries) => new(JsonValKind.Object, null, null, entries);
}
