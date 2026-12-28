using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Declaration-only <see cref="AIFunctionDeclaration"/> advertising the canonical Open Intelligent UI
/// <c>generateSandboxedUi</c> tool to an <see cref="IChatClient"/> without making it locally invocable by
/// <see cref="FunctionInvokingChatClient"/>.
/// </summary>
public sealed class IntelligentUiToolDeclaration : AIFunctionDeclaration
{
    private static readonly JsonElement CanonicalSchema = ParseCanonicalSchema();

    private readonly string _name;
    private readonly string _description;
    private readonly JsonElement _jsonSchema;

    /// <summary>
    /// Initializes a new <see cref="IntelligentUiToolDeclaration"/> using the canonical <c>generateSandboxedUi</c>
    /// name, description, and JSON Schema.
    /// </summary>
    public IntelligentUiToolDeclaration(
        string? description = null,
        JsonElement? jsonSchema = null,
        string name = IntelligentUiConstants.ToolName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        _name = name;
        _description = string.IsNullOrWhiteSpace(description)
            ? IntelligentUiPrompts.GenerateSandboxedUiDescription
            : description;
        _jsonSchema = jsonSchema is { ValueKind: JsonValueKind.Object } customSchema
            ? customSchema.Clone()
            : CanonicalSchema;
    }

    /// <inheritdoc />
    public override string Name => _name;

    /// <inheritdoc />
    public override string Description => _description;

    /// <inheritdoc />
    public override JsonElement JsonSchema => _jsonSchema;

    private static JsonElement ParseCanonicalSchema()
    {
        using var doc = JsonDocument.Parse("""
            {
              "type": "object",
              "properties": {
                "title": {
                  "type": "string",
                  "description": "Optional short human-readable title for the widget (used for multi-turn conversation summaries)."
                },
                "summary": {
                  "type": "string",
                  "description": "Optional one-sentence summary of what the widget displays or computes."
                },
                "libraries": {
                  "type": "array",
                  "items": { "type": "string" },
                  "description": "Optional list of external CDN libraries loaded by the widget (e.g., chart.js, d3, three)."
                },
                "initialHeight": {
                  "type": "number",
                  "description": "Estimated initial height of the UI container in pixels (typically 200-600) before sandbox autosizing."
                },
                "placeholderMessages": {
                  "type": "array",
                  "items": { "type": "string" },
                  "description": "2-4 short status phrases shown while styles and markup stream in."
                },
                "css": {
                  "type": "string",
                  "description": "Complete CSS stylesheet injected before HTML preview begins."
                },
                "html": {
                  "type": "string",
                  "description": "Self-contained HTML markup (may include inline SVG, canvas, and CDN <script>/<link> tags)."
                },
                "jsFunctions": {
                  "type": "string",
                  "description": "Reusable JavaScript helper functions executed as a classic script after the final DOM mounts (no top-level await)."
                },
                "jsExpressions": {
                  "type": "array",
                  "items": { "type": "string" },
                  "description": "Ordered JavaScript initialization/interaction expressions executed sequentially after jsFunctions (no top-level await)."
                }
              },
              "required": ["initialHeight", "css", "html"]
            }
            """);
        return doc.RootElement.Clone();
    }
}
