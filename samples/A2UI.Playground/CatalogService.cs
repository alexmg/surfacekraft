using System.Text.Json.Nodes;
using A2UI.AgentSdk.BasicCatalog;
using A2UI.AgentSdk.CatalogTransformers;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.InferenceFormats.DirectJson;
using A2UI.AgentSdk.InferenceFormats.Express;
using A2UI.AgentSdk.Processor;
using A2UI.AgentSdk.Schema;
using A2UI.AgentSdk.Transformers.Macros;
using A2UI.Hosting.AGUI;

namespace A2uiPlayground.Sample;

/// <summary>
/// Loads the Playground's exported A2UI 1.0 catalog from <c>ClientApp</c> (<c>samples/A2UI.Playground/ClientApp</c>),
/// configures server-side macro expansion (<c>FlightCard</c>, <c>ProductCard</c>) via <see cref="MacroExpander"/>,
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
        "samples",
        "A2UI.Playground",
        "ClientApp",
        "src",
        "a2ui",
        "export",
        "inference-catalog.json",
    ];

    private readonly Lazy<CatalogInspectionPayload> _inspection;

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

        _inspection = new Lazy<CatalogInspectionPayload>(
            () => BuildCatalogInspection(loggerFactory),
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public string CatalogPath { get; }
    public string CatalogId { get; }
    public A2uiCatalog Catalog { get; }
    public A2uiCatalog TransportCatalog { get; }
    public A2uiGenerator Generator { get; }
    public MacroExpander MacroExpander { get; }
    public A2uiExpressDecompilerService DecompilerService { get; }
    public JsonObject RendererCapabilities { get; }

    public CatalogInspectionPayload GetCatalogInspection() => _inspection.Value;

    private CatalogInspectionPayload BuildCatalogInspection(ILoggerFactory loggerFactory)
    {
        var inferenceEntry = BuildEntry(
            id: "playground-inference",
            name: "Playground v1.0 (Inference)",
            description: "121 browser primitives + 2 server macros (FlightCard, ProductCard); WeatherReport pruned.",
            catalog: Catalog,
            generator: Generator,
            capabilities: RendererCapabilities,
            prunedComponents: PrunedServerMacros.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            macros: PlaygroundMacros.All);

        var transportConfig = new CatalogConfig(TransportCatalog, loggerFactory: loggerFactory);
        var transportGenerator = new A2uiGenerator([transportConfig], loggerFactory: loggerFactory);
        var transportCaps = new JsonObject
        {
            [A2uiSurfaceEmitter.A2uiVersion] = new JsonObject
            {
                ["supportedCatalogIds"] = new JsonArray(TransportCatalog.CatalogId),
            },
        };
        var transportEntry = BuildEntry(
            id: "playground-transport",
            name: "Playground v1.0 (Transport)",
            description: "121 standard A2UI v1.0 primitives delivered to the browser after MacroExpander runs.",
            catalog: TransportCatalog,
            generator: transportGenerator,
            capabilities: transportCaps,
            prunedComponents: ServerOnlyMacros.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            macros: []);

        var basicConfig = BasicCatalog.GetConfig(A2uiVersion.V10);
        var basicCatalog = basicConfig.TransformedCatalog;
        var basicGenerator = new A2uiGenerator([basicConfig], loggerFactory: loggerFactory);
        var basicCaps = new JsonObject
        {
            [A2uiSurfaceEmitter.A2uiVersion] = new JsonObject
            {
                ["supportedCatalogIds"] = new JsonArray(basicCatalog.CatalogId),
            },
        };
        var basicEntry = BuildEntry(
            id: "basic-v10",
            name: "Basic Catalog v1.0 (Bundled)",
            description: "Standard A2UI v1.0 specification catalog bundled inside A2UI.AgentSdk.",
            catalog: basicCatalog,
            generator: basicGenerator,
            capabilities: basicCaps,
            prunedComponents: [],
            macros: []);

        return new CatalogInspectionPayload(
            ActiveCatalogId: CatalogId,
            Catalogs: [inferenceEntry, transportEntry, basicEntry]);
    }

    private static CatalogInspectionEntry BuildEntry(
        string id,
        string name,
        string description,
        A2uiCatalog catalog,
        A2uiGenerator generator,
        JsonObject capabilities,
        IReadOnlyList<string> prunedComponents,
        IReadOnlyList<MacroDefinition> macros)
    {
        var expressSnippet = generator
            .CreateProcessor(capabilities, new ExpressFormatFactory(surfaceId: "ui-demo"))
            .PromptSnippet;
        var jsonSnippet = generator
            .CreateProcessor(capabilities, new DirectJsonFormatFactory())
            .PromptSnippet;

        var components = catalog.Components
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => new CatalogComponentInfo(
                Name: kv.Key,
                Description: kv.Value.Description,
                IsMacro: macros.Any(m => string.Equals(m.Name, kv.Key, StringComparison.Ordinal))))
            .ToArray();

        var macroInfos = macros
            .Select(m => new CatalogMacroInfo(
                Name: m.Name,
                Description: m.Description,
                Parameters: m.Parameters
                    .Select(p => new CatalogMacroParameterInfo(p.Name, p.Kind.ToString(), p.Required))
                    .ToArray()))
            .ToArray();

        return new CatalogInspectionEntry(
            Id: id,
            Name: name,
            CatalogId: catalog.CatalogId,
            ProtocolVersion: catalog.Version.CanonicalValue(),
            Description: description,
            ComponentCount: components.Length,
            MacroCount: macroInfos.Length,
            PrunedComponents: prunedComponents,
            Macros: macroInfos,
            Components: components,
            Prompts: new CatalogPromptsInfo(
                Express: new CatalogPromptVariant(expressSnippet, expressSnippet.Length),
                Json: new CatalogPromptVariant(jsonSnippet, jsonSnippet.Length)));
    }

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

        var contentRootCandidate = Path.Combine(
            contentRootPath,
            "ClientApp",
            "src",
            "a2ui",
            "export",
            "inference-catalog.json");
        if (File.Exists(contentRootCandidate))
        {
            return Path.GetFullPath(contentRootCandidate);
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
            "Could not locate Playground inference-catalog.json at samples/A2UI.Playground/ClientApp/src/a2ui/export/inference-catalog.json. " +
            "Run 'pnpm catalog:export' in samples/A2UI.Playground/ClientApp or set PLAYGROUND_CATALOG_PATH.");
    }
}

public sealed record CatalogInspectionPayload(
    string ActiveCatalogId,
    IReadOnlyList<CatalogInspectionEntry> Catalogs);

public sealed record CatalogInspectionEntry(
    string Id,
    string Name,
    string CatalogId,
    string ProtocolVersion,
    string Description,
    int ComponentCount,
    int MacroCount,
    IReadOnlyList<string> PrunedComponents,
    IReadOnlyList<CatalogMacroInfo> Macros,
    IReadOnlyList<CatalogComponentInfo> Components,
    CatalogPromptsInfo Prompts);

public sealed record CatalogMacroInfo(
    string Name,
    string? Description,
    IReadOnlyList<CatalogMacroParameterInfo> Parameters);

public sealed record CatalogMacroParameterInfo(
    string Name,
    string Kind,
    bool Required);

public sealed record CatalogComponentInfo(
    string Name,
    string? Description,
    bool IsMacro);

public sealed record CatalogPromptsInfo(
    CatalogPromptVariant Express,
    CatalogPromptVariant Json);

public sealed record CatalogPromptVariant(
    string Snippet,
    int Chars);
