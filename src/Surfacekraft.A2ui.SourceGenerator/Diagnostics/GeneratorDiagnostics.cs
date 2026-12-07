using Microsoft.CodeAnalysis;

namespace Surfacekraft.A2ui.SourceGenerator.Diagnostics;

internal static class GeneratorDiagnostics
{
    public static readonly DiagnosticDescriptor InvalidJson = new(
        id: "A2UI0001",
        title: "Invalid A2UI catalog JSON",
        messageFormat: "Failed to parse A2UI catalog JSON file '{0}': {1}",
        category: "Surfacekraft.A2ui.SourceGenerator",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidCatalogSchema = new(
        id: "A2UI0002",
        title: "Invalid A2UI catalog schema",
        messageFormat: "File '{0}' is marked as an A2UI catalog but does not define a valid catalog object with 'components': {1}",
        category: "Surfacekraft.A2ui.SourceGenerator",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidProtocolVersion = new(
        id: "A2UI0003",
        title: "Unsupported A2UI protocol version",
        messageFormat: "A2UI catalog '{0}' specifies unsupported A2uiProtocolVersion '{1}'. Expected '0.9', '0.9.1', or '1.0'.",
        category: "Surfacekraft.A2ui.SourceGenerator",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor CatalogGenerationWarning = new(
        id: "A2UI0004",
        title: "A2UI catalog schema warning",
        messageFormat: "While generating catalog '{0}': {1}",
        category: "Surfacekraft.A2ui.SourceGenerator",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);
}
