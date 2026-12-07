using System.Text;
using Surfacekraft.A2ui.SourceGenerator.Diagnostics;
using Surfacekraft.A2ui.SourceGenerator.Emission;
using Surfacekraft.A2ui.SourceGenerator.Model;
using Surfacekraft.A2ui.SourceGenerator.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Surfacekraft.A2ui.SourceGenerator;

/// <summary>
/// Incremental Roslyn source generator that reads A2UI v0.9 / v1.0 catalog JSON files from
/// <c>&lt;AdditionalFiles&gt;</c> and emits strongly-typed C# component builders, property enums,
/// nested models, dynamic value helpers, child slot helpers, and catalog function builders.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class A2uiCatalogGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var parsedCatalogs = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Select(static (pair, ct) => ExtractInputOptions(pair.Left, pair.Right, ct))
            .Where(static input => input is not null)
            .Select(static (input, _) => CatalogSchemaParser.Parse(input!))
            .Where(static result => result is not null);

        context.RegisterSourceOutput(parsedCatalogs, static (spc, result) =>
        {
            if (result is null)
            {
                return;
            }

            foreach (var diag in result.Diagnostics)
            {
                var descriptor = diag.Kind switch
                {
                    DiagnosticKind.InvalidJson => GeneratorDiagnostics.InvalidJson,
                    DiagnosticKind.InvalidCatalogSchema => GeneratorDiagnostics.InvalidCatalogSchema,
                    DiagnosticKind.InvalidProtocolVersion => GeneratorDiagnostics.InvalidProtocolVersion,
                    _ => GeneratorDiagnostics.CatalogGenerationWarning,
                };

                spc.ReportDiagnostic(Diagnostic.Create(
                    descriptor,
                    Location.None,
                    Path.GetFileName(diag.FilePath),
                    diag.Detail));
            }

            if (result.Catalog is null)
            {
                return;
            }

            var emittedFiles = CatalogSourceEmitter.Emit(result.Catalog);
            foreach (var file in emittedFiles)
            {
                spc.AddSource(file.HintName, SourceText.From(file.Content, Encoding.UTF8));
            }
        });
    }

    private static CatalogInputOptions? ExtractInputOptions(
        AdditionalText file,
        AnalyzerConfigOptionsProvider optionsProvider,
        CancellationToken cancellationToken)
    {
        var sourceText = file.GetText(cancellationToken);
        if (sourceText is null)
        {
            return null;
        }

        var fileOptions = optionsProvider.GetOptions(file);
        var globalOptions = optionsProvider.GlobalOptions;

        fileOptions.TryGetValue("build_metadata.AdditionalFiles.A2uiCatalog", out var explicitCatalogFlag);
        fileOptions.TryGetValue("build_metadata.AdditionalFiles.A2uiNamespace", out var namespaceOverride);
        fileOptions.TryGetValue("build_metadata.AdditionalFiles.A2uiClassName", out var classNameOverride);
        fileOptions.TryGetValue("build_metadata.AdditionalFiles.A2uiProtocolVersion", out var protocolVersionOverride);
        fileOptions.TryGetValue("build_metadata.AdditionalFiles.A2uiIncludeComponents", out var includeComponents);
        fileOptions.TryGetValue("build_metadata.AdditionalFiles.A2uiExcludeComponents", out var excludeComponents);
        fileOptions.TryGetValue("build_metadata.AdditionalFiles.A2uiAccessibility", out var accessibility);
        fileOptions.TryGetValue("build_metadata.AdditionalFiles.A2uiEmitDefaultCatalogId", out var emitDefaultCatalogIdStr);

        globalOptions.TryGetValue("build_property.A2uiGeneratorNamespace", out var globalNamespace);
        globalOptions.TryGetValue("build_property.RootNamespace", out var rootNamespace);

        var emitDefaultCatalogId = string.Equals(emitDefaultCatalogIdStr?.Trim(), "true", StringComparison.OrdinalIgnoreCase);

        return new CatalogInputOptions(
            FilePath: file.Path,
            Content: sourceText.ToString(),
            ExplicitCatalogFlag: NormalizeOption(explicitCatalogFlag),
            NamespaceOverride: NormalizeOption(namespaceOverride),
            GlobalNamespace: NormalizeOption(globalNamespace),
            RootNamespace: NormalizeOption(rootNamespace),
            ClassNameOverride: NormalizeOption(classNameOverride),
            ProtocolVersionOverride: NormalizeOption(protocolVersionOverride),
            IncludeComponents: NormalizeOption(includeComponents),
            ExcludeComponents: NormalizeOption(excludeComponents),
            Accessibility: NormalizeOption(accessibility),
            EmitDefaultCatalogId: emitDefaultCatalogId);
    }

    private static string? NormalizeOption(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value!.Trim();
}
