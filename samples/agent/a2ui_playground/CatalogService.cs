using System.Text.Json.Nodes;
using A2UI.AgentSdk.CatalogTransformers;
using A2UI.AgentSdk.Processor;
using A2UI.AgentSdk.Schema;
using A2UI.AgentSdk.Transformers.Macros;
using A2UI.Hosting.AGUI;

namespace A2uiPlayground.Sample;

/// <summary>
/// Loads CopilotKit Playground's exported A2UI 1.0 catalog from the submodule, configures
/// server-side macro expansion (<c>FlightCard</c>, <c>ProductCard</c>) via <see cref="MacroExpander"/>,
/// prunes unimplemented external-API macros (<c>WeatherReport</c>), and exposes
/// <see cref="A2uiGenerator"/> and <see cref="A2uiExpressDecompilerService"/>.
/// </summary>
public sealed class CatalogService
{
    /// <summary>Macros that require external data loaders not wired into this sample and are pruned from inference.</summary>
    public static readonly IReadOnlySet<string> PrunedServerMacros = new HashSet<string>(StringComparer.Ordinal)
    {
        "WeatherReport",
    };

    /// <summary>All server-only macro components absent from the client transport catalog.</summary>
    public static readonly IReadOnlySet<string> ServerOnlyMacros = new HashSet<string>(StringComparer.Ordinal)
    {
        "FlightCard",
        "ProductCard",
        "WeatherReport",
    };

    private static readonly string[] RelativeCatalogSegments =
    [
        "CopilotKit",
        "examples",
        "showcases",
        "a2ui-playground",
        "src",
        "a2ui",
        "export",
        "inference-catalog.json",
    ];

    public CatalogService(
        PlaygroundOptions options,
        IHostEnvironment environment,
        ILoggerFactory loggerFactory)
    {
        var catalogPath = ResolveCatalogPath(options.CatalogPath, environment.ContentRootPath);
        CatalogPath = catalogPath;

        var rawCatalog = new FileSystemCatalogProvider(catalogPath).Load();

        var inferenceComponents = rawCatalog.Components.Keys
            .Where(name => !PrunedServerMacros.Contains(name))
            .ToList();
        var transportComponents = rawCatalog.Components.Keys
            .Where(name => !ServerOnlyMacros.Contains(name))
            .ToList();

        var inferenceConfig = new CatalogConfig(
            rawCatalog,
            transformers: [new ComponentPruningTransformer(inferenceComponents)],
            loggerFactory: loggerFactory);
        var transportCatalog = new ComponentPruningTransformer(transportComponents).Transform(rawCatalog);

        Catalog = inferenceConfig.TransformedCatalog;
        TransportCatalog = transportCatalog;
        CatalogId = Catalog.CatalogId;

        MacroExpander = new MacroExpander(
            macros: PlaygroundMacros.All,
            catalogId: CatalogId,
            baseCatalogs: [transportCatalog],
            protocolVersion: A2uiSurfaceEmitter.A2uiVersion,
            onError: MacroErrorPolicy.Passthrough,
            loggerFactory: loggerFactory);

        Generator = new A2uiGenerator([inferenceConfig], loggerFactory: loggerFactory);
        DecompilerService = new A2uiExpressDecompilerService(
            Catalog,
            protocolVersion: A2uiSurfaceEmitter.A2uiVersion,
            loggerFactory: loggerFactory);

        RendererCapabilities = new JsonObject
        {
            [A2uiSurfaceEmitter.A2uiVersion] = new JsonObject
            {
                ["supportedCatalogIds"] = new JsonArray(CatalogId),
            },
        };
    }

    public string CatalogPath { get; }
    public string CatalogId { get; }
    public A2uiCatalog Catalog { get; }
    public A2uiCatalog TransportCatalog { get; }
    public A2uiGenerator Generator { get; }
    public MacroExpander MacroExpander { get; }
    public A2uiExpressDecompilerService DecompilerService { get; }
    public JsonObject RendererCapabilities { get; }

    private static string ResolveCatalogPath(string? configuredPath, string contentRootPath)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            if (!File.Exists(configuredPath))
            {
                throw new FileNotFoundException(
                    $"Configured PLAYGROUND_CATALOG_PATH was not found: '{configuredPath}'.",
                    configuredPath);
            }

            return Path.GetFullPath(configuredPath);
        }

        foreach (var startDir in new[] { contentRootPath, AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            if (string.IsNullOrWhiteSpace(startDir))
            {
                continue;
            }

            var current = new DirectoryInfo(startDir);
            while (current is not null)
            {
                var candidate = Path.Combine([current.FullName, .. RelativeCatalogSegments]);
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                current = current.Parent;
            }
        }

        throw new FileNotFoundException(
            "Could not locate CopilotKit Playground's inference-catalog.json. " +
            "Initialize the CopilotKit submodule (./scripts/Update-CopilotKitSubmodule.ps1) or set PLAYGROUND_CATALOG_PATH.");
    }
}
