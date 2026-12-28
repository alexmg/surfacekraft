using System.Text.Json;
using System.Text.Json.Nodes;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Typed server-registered host function exposed to Open Intelligent UI sandboxes via
/// <c>Websandbox.connection.remote.&lt;Name&gt;(args)</c> and mediated by a host endpoint.
/// </summary>
public sealed class IntelligentUiHostFunction
{
    private static readonly JsonElement DefaultEmptySchema = ParseEmptyObjectSchema();

    /// <summary>Initializes a new <see cref="IntelligentUiHostFunction"/>.</summary>
    public IntelligentUiHostFunction(
        string name,
        string description,
        Func<JsonObject?, CancellationToken, Task<JsonNode?>> handler,
        JsonElement? parametersSchema = null,
        bool readOnlyHint = true,
        bool destructiveHint = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(handler);

        Name = name.Trim();
        Description = description.Trim();
        Handler = handler;
        ParametersSchema = parametersSchema is { ValueKind: JsonValueKind.Object } schema
            ? schema.Clone()
            : DefaultEmptySchema;
        ReadOnlyHint = readOnlyHint;
        DestructiveHint = destructiveHint;
    }

    /// <summary>Gets the JavaScript function name exposed on <c>Websandbox.connection.remote</c>.</summary>
    public string Name { get; }

    /// <summary>Gets the concise description advertised to the LLM.</summary>
    public string Description { get; }

    /// <summary>Gets the JSON Schema object describing accepted arguments.</summary>
    public JsonElement ParametersSchema { get; }

    /// <summary>Gets a value indicating whether the function is side-effect free (read-only).</summary>
    public bool ReadOnlyHint { get; }

    /// <summary>Gets a value indicating whether the function performs a destructive or irreversible action.</summary>
    public bool DestructiveHint { get; }

    /// <summary>Gets the async handler invoked when host policy authorizes execution.</summary>
    public Func<JsonObject?, CancellationToken, Task<JsonNode?>> Handler { get; }

    private static JsonElement ParseEmptyObjectSchema()
    {
        using var doc = JsonDocument.Parse("""{"type":"object","properties":{}}""");
        return doc.RootElement.Clone();
    }
}
