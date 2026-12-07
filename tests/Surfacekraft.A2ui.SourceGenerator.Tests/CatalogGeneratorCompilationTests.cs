using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Surfacekraft.A2ui.SourceGenerator.Tests;

public sealed class CatalogGeneratorCompilationTests
{
    public static IEnumerable<object[]> RealRepoCatalogs()
    {
        yield return new object[] { "A2UI/catalogs/basic/v0_9/catalog.json", "BasicV09", "BasicCatalogV09", null! };
        yield return new object[] { "A2UI/catalogs/basic/v0_9_1/catalog.json", "BasicV091", "BasicCatalogV091", null! };
        yield return new object[] { "A2UI/catalogs/basic/v1/catalog.json", "BasicV10", "BasicCatalogV10", null! };
        yield return new object[] { "A2UI/catalogs/minimal/v0_9/catalog.json", "MinimalV09", "MinimalCatalogV09", null! };
        yield return new object[] { "A2UI/catalogs/vegachart/v0_9/catalog.json", "VegaChartV09", "VegaChartV09Catalog", null! };
        yield return new object[] { "A2UI/catalogs/vegachart/v1/catalog.json", "VegaChartV10", "VegaChartV10Catalog", null! };
        yield return new object[] { "A2UI/catalogs/mcp/v1/catalog.json", "McpV10", "McpV10Catalog", null! };
        yield return new object[] { "samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/export/inference-catalog.json", "PlaygroundFull", "PlaygroundFullCatalog", null! };
        yield return new object[] { "samples/Surfacekraft.A2ui.Playground/ClientApp/src/a2ui/export/inference-catalog.json", "PlaygroundPruned", "PlaygroundPrunedCatalog", "FlightCard,ProductCard,WeatherReport" };
    }

    [Theory]
    [MemberData(nameof(RealRepoCatalogs))]
    public void GeneratesAndCompilesCleanly_ForAllRealCatalogs(
        string relativePath,
        string nsSuffix,
        string className,
        string? excludeComponents)
    {
        var fullPath = Path.Combine(GeneratorTestHelper.FindRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        var json = File.ReadAllText(fullPath);

        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["build_metadata.AdditionalFiles.A2uiCatalog"] = "true",
            ["build_metadata.AdditionalFiles.A2uiNamespace"] = $"Surfacekraft.A2ui.GeneratedTests.{nsSuffix}",
            ["build_metadata.AdditionalFiles.A2uiClassName"] = className,
        };
        if (!string.IsNullOrEmpty(excludeComponents))
        {
            metadata["build_metadata.AdditionalFiles.A2uiExcludeComponents"] = excludeComponents!;
        }

        var (runResult, _, compDiagnostics) = GeneratorTestHelper.RunAndCompile(json, fullPath, metadata);

        runResult.Diagnostics.Should().BeEmpty();
        runResult.GeneratedTrees.Should().NotBeEmpty();

        var errorsAndWarnings = compDiagnostics
            .Where(d => d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning)
            .ToList();
        errorsAndWarnings.Should().BeEmpty(
            "generated code for {0} should compile cleanly, but got:\n{1}",
            relativePath,
            string.Join("\n", errorsAndWarnings.Select(d => d.ToString())));
    }

    [Fact]
    public void PreservesExactNamespaceAndClassNameCasing()
    {
        var json = """
            {
              "catalogId": "https://example.com/v1/catalog.json",
              "protocolVersion": "1.0",
              "components": {
                "Badge": {
                  "type": "object",
                  "properties": {
                    "component": { "const": "Badge" },
                    "label": { "$ref": "common_types.json#/$defs/DynamicString" }
                  },
                  "required": ["component", "label"]
                }
              }
            }
            """;

        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["build_metadata.AdditionalFiles.A2uiCatalog"] = "true",
            ["build_metadata.AdditionalFiles.A2uiNamespace"] = "Surfacekraft.A2ui.CustomSDK.Widgets",
            ["build_metadata.AdditionalFiles.A2uiClassName"] = "ACMECatalog",
        };

        var (runResult, _, compDiagnostics) = GeneratorTestHelper.RunAndCompile(
            json,
            "acme.json",
            metadata,
            consumerCode: """
                using Surfacekraft.A2ui.CustomSDK.Widgets;
                public static class Probe
                {
                    public static Badge Make() => ACMECatalog.Badge("New");
                }
                """);

        runResult.Diagnostics.Should().BeEmpty();
        compDiagnostics.Where(d => d.Severity >= DiagnosticSeverity.Warning).Should().BeEmpty();

        var catalogFile = runResult.Results[0].GeneratedSources.Single(s => s.HintName.EndsWith(".Catalog.g.cs", StringComparison.Ordinal));
        catalogFile.SourceText.ToString().Should().Contain("namespace Surfacekraft.A2ui.CustomSDK.Widgets;");
        catalogFile.SourceText.ToString().Should().Contain("public static partial class ACMECatalog");
    }

    [Fact]
    public void SupportsIncludeFilter_InternalAccessibility_AndDefaultCatalogIdEmission()
    {
        var json = """
            {
              "catalogId": "https://example.com/v1/filtered.json",
              "protocolVersion": "1.0",
              "components": {
                "IncludedWidget": {
                  "type": "object",
                  "properties": {
                    "component": { "const": "IncludedWidget" },
                    "text": { "$ref": "common_types.json#/$defs/DynamicString" }
                  },
                  "required": ["component", "text"]
                },
                "ExcludedWidget": {
                  "type": "object",
                  "properties": {
                    "component": { "const": "ExcludedWidget" }
                  },
                  "required": ["component"]
                }
              }
            }
            """;

        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["build_metadata.AdditionalFiles.A2uiCatalog"] = "true",
            ["build_metadata.AdditionalFiles.A2uiNamespace"] = "MyApp.InternalCatalog",
            ["build_metadata.AdditionalFiles.A2uiClassName"] = "FilteredCatalog",
            ["build_metadata.AdditionalFiles.A2uiIncludeComponents"] = "IncludedWidget",
            ["build_metadata.AdditionalFiles.A2uiAccessibility"] = "internal",
            ["build_metadata.AdditionalFiles.A2uiEmitDefaultCatalogId"] = "true",
        };

        var (runResult, _, compDiagnostics) = GeneratorTestHelper.RunAndCompile(json, "filtered.json", metadata);

        runResult.Diagnostics.Should().BeEmpty();
        compDiagnostics.Where(d => d.Severity >= DiagnosticSeverity.Warning).Should().BeEmpty();

        var catalogText = runResult.Results[0].GeneratedSources.Single(s => s.HintName.EndsWith(".Catalog.g.cs", StringComparison.Ordinal)).SourceText.ToString();
        var compText = runResult.Results[0].GeneratedSources.Single(s => s.HintName.EndsWith(".Components.g.cs", StringComparison.Ordinal)).SourceText.ToString();

        catalogText.Should().Contain("internal static partial class FilteredCatalog");
        catalogText.Should().Contain("IncludedWidget");
        catalogText.Should().NotContain("ExcludedWidget");
        compText.Should().Contain("internal partial class IncludedWidget");
        compText.Should().Contain("[global::Surfacekraft.A2ui.AgentSdk.Builder.DefaultCatalogId(FilteredCatalog.CatalogId)]");
    }

    [Fact]
    public void ReportsA2ui0001_OnMalformedJson()
    {
        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["build_metadata.AdditionalFiles.A2uiCatalog"] = "true",
        };

        var (runResult, _, _) = GeneratorTestHelper.RunAndCompile("{ \"catalogId\": [unterminated", "broken.json", metadata);

        runResult.Diagnostics.Should().ContainSingle(d => d.Id == "A2UI0001" && d.Severity == DiagnosticSeverity.Error);
        runResult.GeneratedTrees.Should().BeEmpty();
    }

    [Fact]
    public void ReportsA2ui0002_WhenExplicitlyMarkedJsonIsNotACatalog()
    {
        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["build_metadata.AdditionalFiles.A2uiCatalog"] = "true",
        };

        var (runResult, _, _) = GeneratorTestHelper.RunAndCompile("""{ "logging": { "level": "info" } }""", "appsettings.json", metadata);

        runResult.Diagnostics.Should().ContainSingle(d => d.Id == "A2UI0002" && d.Severity == DiagnosticSeverity.Error);
        runResult.GeneratedTrees.Should().BeEmpty();
    }

    [Fact]
    public void SilentlySkipsUnrelatedJsonFiles_WhenNotExplicitlyMarked()
    {
        var (runResult, _, _) = GeneratorTestHelper.RunAndCompile("""{ "logging": { "level": "info" } }""", "appsettings.json");

        runResult.Diagnostics.Should().BeEmpty();
        runResult.GeneratedTrees.Should().BeEmpty();
    }

    [Fact]
    public void ReportsA2ui0003_OnInvalidProtocolVersionOverride()
    {
        var json = """
            {
              "catalogId": "https://example.com/custom.json",
              "components": {
                "Tile": {
                  "type": "object",
                  "properties": { "component": { "const": "Tile" } },
                  "required": ["component"]
                }
              }
            }
            """;

        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["build_metadata.AdditionalFiles.A2uiCatalog"] = "true",
            ["build_metadata.AdditionalFiles.A2uiProtocolVersion"] = "2.5",
        };

        var (runResult, _, _) = GeneratorTestHelper.RunAndCompile(json, "custom.json", metadata);

        runResult.Diagnostics.Should().ContainSingle(d => d.Id == "A2UI0003" && d.Severity == DiagnosticSeverity.Error);
        runResult.GeneratedTrees.Should().BeEmpty();
    }

    [Fact]
    public void IncrementalPipeline_CachesOutputs_WhenUnrelatedCSharpChanges_AndRegeneratesWhenCatalogChanges()
    {
        const string initialCatalog = """
            {
              "catalogId": "https://example.com/v1/cache-test.json",
              "protocolVersion": "1.0",
              "components": {
                "Banner": {
                  "type": "object",
                  "properties": {
                    "component": { "const": "Banner" },
                    "message": { "$ref": "common_types.json#/$defs/DynamicString" }
                  },
                  "required": ["component", "message"]
                }
              }
            }
            """;

        const string updatedCatalog = """
            {
              "catalogId": "https://example.com/v1/cache-test.json",
              "protocolVersion": "1.0",
              "components": {
                "Banner": {
                  "type": "object",
                  "properties": {
                    "component": { "const": "Banner" },
                    "message": { "$ref": "common_types.json#/$defs/DynamicString" },
                    "dismissible": { "$ref": "common_types.json#/$defs/DynamicBoolean" }
                  },
                  "required": ["component", "message"]
                }
              }
            }
            """;

        var filePath = "cache-test.json";
        var initialText = new GeneratorTestHelper.InMemoryAdditionalText(filePath, initialCatalog);
        var optionsProvider = new GeneratorTestHelper.InMemoryAnalyzerConfigOptionsProvider(
            new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
            {
                [filePath] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["build_metadata.AdditionalFiles.A2uiCatalog"] = "true",
                    ["build_metadata.AdditionalFiles.A2uiNamespace"] = "CacheTest.Generated",
                    ["build_metadata.AdditionalFiles.A2uiClassName"] = "CacheCatalog",
                },
            },
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

        var generator = new A2uiCatalogGenerator().AsSourceGenerator();
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
        var driverOptions = new GeneratorDriverOptions(
            disabledOutputs: IncrementalGeneratorOutputKind.None,
            trackIncrementalGeneratorSteps: true);

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: new[] { generator },
            additionalTexts: new AdditionalText[] { initialText },
            parseOptions: parseOptions,
            optionsProvider: optionsProvider,
            driverOptions: driverOptions);

        // Run 1: initial generation
        var comp1 = GeneratorTestHelper.CreateEmptyCompilation(
            CSharpSyntaxTree.ParseText("public class App { public int X => 1; }", parseOptions));
        driver = driver.RunGenerators(comp1);
        var run1 = driver.GetRunResult().Results[0];
        run1.GeneratedSources.Should().NotBeEmpty();

        // Run 2: unrelated C# edit -> generator output must be fully cached
        var comp2 = comp1.AddSyntaxTrees(
            CSharpSyntaxTree.ParseText("public class Unrelated { public string Name => \"v2\"; }", parseOptions));
        driver = driver.RunGenerators(comp2);
        var run2 = driver.GetRunResult().Results[0];

        run2.TrackedOutputSteps.Should().NotBeEmpty();
        foreach (var (_, steps) in run2.TrackedOutputSteps)
        {
            foreach (var step in steps)
            {
                foreach (var (_, reason) in step.Outputs)
                {
                    reason.Should().BeOneOf(IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged);
                }
            }
        }

        // Run 3: modify catalog JSON -> generator output must regenerate with the new property
        var updatedText = new GeneratorTestHelper.InMemoryAdditionalText(filePath, updatedCatalog);
        driver = driver.ReplaceAdditionalText(initialText, updatedText);
        driver = driver.RunGenerators(comp2);
        var run3 = driver.GetRunResult().Results[0];

        var compSource = run3.GeneratedSources
            .Single(s => s.HintName.EndsWith(".Components.g.cs", StringComparison.Ordinal))
            .SourceText.ToString();
        compSource.Should().Contain("Dismissible");

        var outputReasons = run3.TrackedOutputSteps
            .SelectMany(kv => kv.Value)
            .SelectMany(s => s.Outputs)
            .Select(o => o.Reason)
            .ToList();
        outputReasons.Should().Contain(r => r == IncrementalStepRunReason.Modified || r == IncrementalStepRunReason.New);
    }
}
