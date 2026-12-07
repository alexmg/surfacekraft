using AwesomeAssertions;
using Microsoft.CodeAnalysis;

namespace Surfacekraft.A2ui.SourceGenerator.Tests;

public sealed class CatalogGeneratorSnapshotTests
{
    private const string CompactV09CatalogJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "catalogId": "https://example.com/a2ui/v0_9/compact/catalog.json",
          "title": "Compact V09 Catalog",
          "description": "Compact v0.9 snapshot catalog.",
          "components": {
            "Stack": {
              "type": "object",
              "description": "Vertical stack container.",
              "allOf": [
                { "$ref": "common_types.json#/$defs/ComponentCommon" },
                {
                  "type": "object",
                  "properties": {
                    "component": { "const": "Stack" },
                    "children": { "$ref": "common_types.json#/$defs/ChildList" },
                    "align": {
                      "type": "string",
                      "enum": ["start", "center", "end"]
                    }
                  },
                  "required": ["component", "children"]
                }
              ]
            },
            "NoteInput": {
              "type": "object",
              "description": "Validated note input.",
              "allOf": [
                { "$ref": "common_types.json#/$defs/ComponentCommon" },
                { "$ref": "common_types.json#/$defs/Checkable" },
                {
                  "type": "object",
                  "properties": {
                    "component": { "const": "NoteInput" },
                    "label": { "$ref": "common_types.json#/$defs/DynamicString" },
                    "value": { "$ref": "common_types.json#/$defs/DynamicString" }
                  },
                  "required": ["component", "label"]
                }
              ]
            }
          },
          "functions": [
            {
              "name": "notEmpty",
              "description": "Checks that the text is not empty.",
              "returnType": "boolean",
              "parameters": {
                "type": "object",
                "properties": {
                  "value": { "$ref": "common_types.json#/$defs/DynamicString" }
                },
                "required": ["value"]
              }
            }
          ]
        }
        """;

    [Fact]
    public void Snapshot_EnterpriseV10Catalog_MatchesVerifiedSources()
    {
        var catalogPath = Path.Combine(
            GeneratorTestHelper.FindRepoRoot(),
            "tests", "Surfacekraft.A2ui.SourceGenerator.Tests", "TestCatalogs", "enterprise-catalog.json");
        var json = File.ReadAllText(catalogPath);

        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["build_metadata.AdditionalFiles.A2uiCatalog"] = "true",
            ["build_metadata.AdditionalFiles.A2uiNamespace"] = "SnapshotTests.EnterpriseV10",
            ["build_metadata.AdditionalFiles.A2uiClassName"] = "EnterpriseV10Catalog",
            ["build_metadata.AdditionalFiles.A2uiProtocolVersion"] = "1.0",
        };

        VerifySnapshotSet("EnterpriseV10", json, "enterprise-catalog.json", metadata);
    }

    [Fact]
    public void Snapshot_CompactV09Catalog_MatchesVerifiedSources()
    {
        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["build_metadata.AdditionalFiles.A2uiCatalog"] = "true",
            ["build_metadata.AdditionalFiles.A2uiNamespace"] = "SnapshotTests.CompactV09",
            ["build_metadata.AdditionalFiles.A2uiClassName"] = "CompactV09Catalog",
            ["build_metadata.AdditionalFiles.A2uiProtocolVersion"] = "0.9",
        };

        VerifySnapshotSet("CompactV09", CompactV09CatalogJson, "compact-v09.json", metadata);
    }

    private static void VerifySnapshotSet(
        string snapshotGroup,
        string catalogJson,
        string filePath,
        IReadOnlyDictionary<string, string> metadata)
    {
        var (runResult, _, compDiagnostics) = GeneratorTestHelper.RunAndCompile(catalogJson, filePath, metadata);

        runResult.Diagnostics.Should().BeEmpty();
        compDiagnostics.Where(d => d.Severity >= DiagnosticSeverity.Warning).Should().BeEmpty();

        var generated = runResult.Results[0].GeneratedSources
            .OrderBy(s => s.HintName, StringComparer.Ordinal)
            .ToList();
        generated.Should().NotBeEmpty();

        var snapshotDir = Path.Combine(
            GeneratorTestHelper.FindRepoRoot(),
            "tests", "Surfacekraft.A2ui.SourceGenerator.Tests", "Snapshots", snapshotGroup);

        var updateSnapshots = string.Equals(
            Environment.GetEnvironmentVariable("UPDATE_A2UI_SNAPSHOTS"),
            "1",
            StringComparison.Ordinal);

        if (updateSnapshots)
        {
            Directory.CreateDirectory(snapshotDir);
            foreach (var existing in Directory.GetFiles(snapshotDir, "*.verified.txt"))
            {
                File.Delete(existing);
            }

            foreach (var src in generated)
            {
                var target = Path.Combine(snapshotDir, src.HintName + ".verified.txt");
                File.WriteAllText(target, NormalizeLineEndings(src.SourceText.ToString()));
            }
        }

        Directory.Exists(snapshotDir).Should().BeTrue("snapshot directory {0} must exist", snapshotDir);

        var expectedFiles = Directory.GetFiles(snapshotDir, "*.verified.txt")
            .Select(Path.GetFileName)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        var actualFiles = generated
            .Select(s => s.HintName + ".verified.txt")
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        actualFiles.Should().Equal(expectedFiles);

        foreach (var src in generated)
        {
            var expectedPath = Path.Combine(snapshotDir, src.HintName + ".verified.txt");
            var expected = NormalizeLineEndings(File.ReadAllText(expectedPath));
            var actual = NormalizeLineEndings(src.SourceText.ToString());
            actual.Should().Be(expected, "generated source '{0}' should match verified snapshot", src.HintName);
        }
    }

    private static string NormalizeLineEndings(string text) =>
        text.Replace("\r\n", "\n").Replace("\r", "\n");
}
