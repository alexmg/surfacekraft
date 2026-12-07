using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Schema;
using AwesomeAssertions;

namespace Surfacekraft.A2ui.AgentSdk.Tests;

public sealed class AnyOfSchemaAndExpressSignatureTests
{
    private static A2uiCatalog CreateDiagnosticLikeCatalog()
    {
        var schema = JsonNode.Parse("""
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "catalogId": "https://example.org/test-catalog/v1",
          "protocolVersion": "1.0",
          "components": {
            "DiagnosticList": {
              "type": "object",
              "additionalProperties": false,
              "required": ["component", "items"],
              "properties": {
                "component": { "const": "DiagnosticList" },
                "items": {
                  "description": "Diagnostics to list.",
                  "anyOf": [
                    {
                      "type": "array",
                      "items": {
                        "anyOf": [
                          {
                            "type": "object",
                            "additionalProperties": false,
                            "required": ["id", "severity", "message"],
                            "properties": {
                              "id": { "type": "string", "description": "Diagnostic rule ID." },
                              "severity": {
                                "type": "string",
                                "enum": ["error", "warning", "info", "hidden"],
                                "description": "Severity level."
                              },
                              "message": { "type": "string", "description": "Diagnostic message." },
                              "project": { "type": "string", "description": "Owning project." },
                              "file": { "type": "string", "description": "Source file." },
                              "line": { "type": "number", "description": "1-based line number." }
                            }
                          },
                          { "$ref": "common_types.json#/$defs/DataBinding" },
                          { "$ref": "common_types.json#/$defs/FunctionCall" }
                        ]
                      }
                    },
                    { "$ref": "common_types.json#/$defs/DataBinding" },
                    { "$ref": "common_types.json#/$defs/FunctionCall" }
                  ]
                }
              }
            },
            "OptionsPanel": {
              "type": "object",
              "additionalProperties": false,
              "required": ["component", "config"],
              "properties": {
                "component": { "const": "OptionsPanel" },
                "config": {
                  "description": "Panel configuration.",
                  "anyOf": [
                    {
                      "type": "object",
                      "additionalProperties": false,
                      "required": ["mode"],
                      "properties": {
                        "mode": { "type": "string", "enum": ["fast", "deep"], "description": "Scan mode." },
                        "maxItems": { "type": "number", "description": "Optional item cap." }
                      }
                    },
                    { "$ref": "common_types.json#/$defs/DataBinding" },
                    { "$ref": "common_types.json#/$defs/FunctionCall" }
                  ]
                }
              }
            }
          }
        }
        """)!.AsObject();

        return A2uiCatalog.FromJson(schema, protocolVersion: "1.0");
    }

    [Fact]
    public void JsonSchemaEvaluator_AnyOfWrappedArrayOfObjects_SurfacesNestedPropertyErrors()
    {
        var catalog = CreateDiagnosticLikeCatalog();
        var compSchema = catalog.ResolvedComponentSchema("DiagnosticList")!;

        var instance = JsonNode.Parse("""
        {
          "component": "DiagnosticList",
          "items": [
            {
              "id": "CA1707",
              "severity": "Hidden",
              "message": "241 findings",
              "projectName": "WrongKey",
              "filePath": "Program.cs",
              "lineNumber": 10
            },
            {
              "id": "CS8019",
              "severity": "Warning",
              "message": "140 findings"
            }
          ]
        }
        """);

        var errors = JsonSchemaEvaluator.Validate(
            instance,
            compSchema,
            catalog.ValidationSchema,
            "/components/0");
        errors.Should().NotBeEmpty();
        errors.Should().NotContain(e => e.Message.Contains("is not of type 'object'"));
        errors.Should().Contain(e => e.Path.Contains(".items.0."));
    }

    [Fact]
    public void ExpressFormat_UnwrapsAnyOfObjectAndArrayProperties_InComponentSignatures()
    {
        var catalog = CreateDiagnosticLikeCatalog();
        var format = new ExpressFormat([catalog]);
        var prompt = format.PromptGenerator.Generate();

        prompt.Should().Contain("List of maps keys:");
        prompt.Should().Contain("* id - Diagnostic rule ID.");
        prompt.Should().Contain("* severity ('error' | 'warning' | 'info' | 'hidden') - Severity level.");
        prompt.Should().Contain("* project - Owning project.");

        prompt.Should().Contain("Map keys:");
        prompt.Should().Contain("* mode ('fast' | 'deep') - Scan mode.");
        prompt.Should().Contain("* maxItems - Optional item cap.");
    }
}
