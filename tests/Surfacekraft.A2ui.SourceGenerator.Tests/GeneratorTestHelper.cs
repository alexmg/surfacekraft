using System.Collections.Immutable;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Builder;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Surfacekraft.A2ui.SourceGenerator.Tests;

internal static class GeneratorTestHelper
{
    private static readonly Lazy<ImmutableArray<MetadataReference>> CachedReferences = new(BuildMetadataReferences);

    public static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Surfacekraft.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate repository root containing Surfacekraft.slnx.");
    }

    public static (GeneratorDriverRunResult RunResult, Compilation OutputCompilation, ImmutableArray<Diagnostic> CompilationDiagnostics)
        RunAndCompile(
            string catalogJson,
            string filePath = "catalog.json",
            IReadOnlyDictionary<string, string>? fileMetadata = null,
            IReadOnlyDictionary<string, string>? globalOptions = null,
            string? consumerCode = null)
    {
        var additionalText = new InMemoryAdditionalText(filePath, catalogJson);
        var optionsProvider = new InMemoryAnalyzerConfigOptionsProvider(
            fileMetadata is null
                ? new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
                {
                    [filePath] = fileMetadata,
                },
            globalOptions ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

        var syntaxTrees = new List<SyntaxTree>();
        if (!string.IsNullOrWhiteSpace(consumerCode))
        {
            syntaxTrees.Add(CSharpSyntaxTree.ParseText(consumerCode!, new CSharpParseOptions(LanguageVersion.Latest)));
        }

        var compilation = CSharpCompilation.Create(
            assemblyName: "A2uiGeneratorTestAssembly",
            syntaxTrees: syntaxTrees,
            references: CachedReferences.Value,
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        var generator = new A2uiCatalogGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: new[] { generator.AsSourceGenerator() },
            additionalTexts: new AdditionalText[] { additionalText },
            parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
            optionsProvider: optionsProvider);

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out _);
        var runResult = driver.GetRunResult();
        var compDiagnostics = outputCompilation.GetDiagnostics();
        return (runResult, outputCompilation, compDiagnostics);
    }

    public static CSharpCompilation CreateEmptyCompilation(params SyntaxTree[] syntaxTrees) =>
        CSharpCompilation.Create(
            assemblyName: "A2uiIncrementalTestAssembly",
            syntaxTrees: syntaxTrees,
            references: CachedReferences.Value,
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

    private static ImmutableArray<MetadataReference> BuildMetadataReferences()
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string tpa)
        {
            foreach (var p in tpa.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                if (File.Exists(p))
                {
                    paths.Add(p);
                }
            }
        }

        void AddAssembly(Assembly asm)
        {
            if (!string.IsNullOrEmpty(asm.Location) && File.Exists(asm.Location))
            {
                paths.Add(asm.Location);
            }
        }

        AddAssembly(typeof(object).Assembly);
        AddAssembly(typeof(Enumerable).Assembly);
        AddAssembly(typeof(JsonObject).Assembly);
        AddAssembly(typeof(BuilderBaseModel).Assembly);

        return paths.Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToImmutableArray();
    }

    public sealed class InMemoryAdditionalText : AdditionalText
    {
        private readonly SourceText _text;

        public InMemoryAdditionalText(string path, string content)
        {
            Path = path;
            _text = SourceText.From(content, Encoding.UTF8);
        }

        public override string Path { get; }

        public override SourceText GetText(CancellationToken cancellationToken = default) => _text;
    }

    public sealed class InMemoryAnalyzerConfigOptionsProvider : AnalyzerConfigOptionsProvider
    {
        private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _fileOptions;
        private readonly InMemoryAnalyzerConfigOptions _globalOptions;

        public InMemoryAnalyzerConfigOptionsProvider(
            IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> fileOptions,
            IReadOnlyDictionary<string, string> globalOptions)
        {
            _fileOptions = fileOptions;
            _globalOptions = new InMemoryAnalyzerConfigOptions(globalOptions);
        }

        public override AnalyzerConfigOptions GlobalOptions => _globalOptions;

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => InMemoryAnalyzerConfigOptions.Empty;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
        {
            if (_fileOptions.TryGetValue(textFile.Path, out var map))
            {
                return new InMemoryAnalyzerConfigOptions(map);
            }

            return InMemoryAnalyzerConfigOptions.Empty;
        }
    }

    private sealed class InMemoryAnalyzerConfigOptions : AnalyzerConfigOptions
    {
        public static readonly InMemoryAnalyzerConfigOptions Empty = new(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

        private readonly IReadOnlyDictionary<string, string> _values;

        public InMemoryAnalyzerConfigOptions(IReadOnlyDictionary<string, string> values)
        {
            _values = values;
        }

        public override bool TryGetValue(string key, out string value)
        {
            if (_values.TryGetValue(key, out var found))
            {
                value = found;
                return true;
            }

            value = string.Empty;
            return false;
        }
    }
}
