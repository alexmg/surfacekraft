using System.Text.Json.Nodes;
using A2UI.AgentSdk.BasicCatalog;
using A2UI.AgentSdk.CatalogTransformers;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.InferenceFormats.DirectJson;
using A2UI.AgentSdk.InferenceFormats.Express;
using A2UI.AgentSdk.Processor;
using A2UI.AgentSdk.Schema;
using A2UI.AgentSdk.Transformers.Macros;
using A2UI.Extensions.AI;
using A2UI.Hosting.AGUI;

namespace A2uiPlayground.Sample;

public sealed record CatalogProfile(
    string Alias,
    string CatalogId,
    string CatalogPath,
    A2uiCatalog Catalog,
    A2uiCatalog TransportCatalog,
    MacroExpander MacroExpander,
    A2uiExpressDecompilerService DecompilerService,
    JsonObject Capabilities,
    string CSharpCatalogClassName);

/// <summary>
/// Loads both the Playground v1.0 catalog (<c>inference-catalog.json</c>) and the
/// Roslyn CodeLens v1 catalog (<c>codelens-inference-catalog.json</c>), registers them
/// together on a single multi-catalog <see cref="A2uiGenerator"/>, and routes server-side
/// macro expansion, Express decompilation, and C# formatting per catalog.
/// </summary>
public sealed class CatalogService
{
    public const string PlaygroundCatalogId = "https://copilotkit.ai/a2ui/catalogs/playground/v1";
    public const string CodeLensCatalogId = "https://a2ui-dotnet.dev/a2ui/catalogs/roslyn-codelens/v1";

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

    private static readonly string[] RelativePlaygroundCatalogSegments =
    [
        "samples",
        "A2UI.Playground",
        "ClientApp",
        "src",
        "a2ui",
        "export",
        "inference-catalog.json",
    ];

    private static readonly string[] RelativeCodeLensCatalogSegments =
    [
        "samples",
        "A2UI.Playground",
        "ClientApp",
        "src",
        "a2ui",
        "export",
        "codelens-inference-catalog.json",
    ];

    private readonly Lazy<CatalogInspectionPayload> _inspection;

    public CatalogService(
        PlaygroundOptions options,
        IHostEnvironment environment,
        ILoggerFactory loggerFactory)
    {
        var playgroundPath = ResolveExportFilePath(
            options.CatalogPath,
            "PLAYGROUND_CATALOG_PATH",
            "inference-catalog.json",
            RelativePlaygroundCatalogSegments,
            environment.ContentRootPath);

        var codeLensPath = ResolveExportFilePath(
            options.CodeLens.CatalogPath,
            "CODELENS_CATALOG_PATH",
            "codelens-inference-catalog.json",
            RelativeCodeLensCatalogSegments,
            environment.ContentRootPath);

        var (playgroundProfile, playgroundConfig) = BuildProfile(
            alias: "playground",
            catalogPath: playgroundPath,
            prunedMacros: PrunedServerMacros,
            serverOnlyMacros: ServerOnlyMacros,
            macros: PlaygroundMacros.All,
            csharpClassName: "PlaygroundCatalog",
            loggerFactory: loggerFactory);

        var (codeLensProfile, codeLensConfig) = BuildProfile(
            alias: "roslyn-codelens",
            catalogPath: codeLensPath,
            prunedMacros: new HashSet<string>(StringComparer.Ordinal),
            serverOnlyMacros: CodeLensMacros.ExpandedMacroNames,
            macros: CodeLensMacros.All,
            csharpClassName: "CodeLensCatalog",
            loggerFactory: loggerFactory);

        Playground = playgroundProfile;
        CodeLens = codeLensProfile;
        Generator = new A2uiGenerator([playgroundConfig, codeLensConfig], loggerFactory: loggerFactory);

        _inspection = new Lazy<CatalogInspectionPayload>(
            () => BuildCatalogInspection(loggerFactory),
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public CatalogProfile Playground { get; }
    public CatalogProfile CodeLens { get; }
    public A2uiGenerator Generator { get; }

    // Backward-compatible properties defaulting to the primary Playground catalog.
    public string CatalogPath => Playground.CatalogPath;
    public string CatalogId => Playground.CatalogId;
    public A2uiCatalog Catalog => Playground.Catalog;
    public A2uiCatalog TransportCatalog => Playground.TransportCatalog;
    public MacroExpander MacroExpander => Playground.MacroExpander;
    public A2uiExpressDecompilerService DecompilerService => Playground.DecompilerService;
    public JsonObject RendererCapabilities => Playground.Capabilities;

    public string CodeLensCatalogPath => CodeLens.CatalogPath;

    public CatalogProfile ResolveProfile(string? catalogIdOrAlias)
    {
        if (!string.IsNullOrWhiteSpace(catalogIdOrAlias))
        {
            var trimmed = catalogIdOrAlias.Trim();
            if (string.Equals(trimmed, CodeLens.CatalogId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "roslyn-codelens", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "codelens", StringComparison.OrdinalIgnoreCase))
            {
                return CodeLens;
            }
        }

        return Playground;
    }

    public CatalogProfile ResolveProfileFromOps(IReadOnlyList<JsonObject>? ops, string? explicitCatalogId = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitCatalogId))
        {
            return ResolveProfile(explicitCatalogId);
        }

        if (ops is { Count: > 0 })
        {
            foreach (var op in ops)
            {
                var catId = op["createSurface"]?["catalogId"]?.GetValue<string>();
                if (!string.IsNullOrWhiteSpace(catId))
                {
                    return ResolveProfile(catId);
                }
            }
        }

        return Playground;
    }

    public IReadOnlyList<JsonObject> ExpandMacros(IReadOnlyList<JsonObject> messages, A2uiRequestContext requestContext)
    {
        ArgumentNullException.ThrowIfNull(messages);

        string? capabilityCatalogId = null;
        if (requestContext.RendererCapabilities is JsonObject caps &&
            caps[A2uiSurfaceEmitter.A2uiVersion] is JsonObject v1 &&
            v1["supportedCatalogIds"] is JsonArray ids &&
            ids.Count > 0)
        {
            capabilityCatalogId = ids[0]?.GetValue<string>();
        }

        var profile = ResolveProfileFromOps(messages, capabilityCatalogId);
        return profile.MacroExpander.TransformToTransport(messages);
    }

    public A2uiExpressDecompilerService ResolveDecompiler(string? catalogId = null, IReadOnlyList<JsonObject>? ops = null) =>
        ResolveProfileFromOps(ops, catalogId).DecompilerService;

    /// <summary>
    /// Builds expanded A2UI v1.0 components + initial dataModel for an <c>OperationProgress</c>
    /// card driven via reactive <c>@path</c> bindings (<c>/progress/*</c>).
    /// </summary>
    public (IReadOnlyList<JsonObject> Components, JsonObject DataModel) BuildOperationProgressSurface(
        string surfaceId,
        string title,
        string? subtitle,
        string status,
        double percent,
        string? phase,
        string? elapsed,
        IReadOnlyList<(string Label, object Value, string? Hint)>? details = null,
        IReadOnlyList<(string Title, string Status, string? Time, string? Description)>? steps = null)
    {
        var dataModel = BuildOperationProgressDataModel(status, percent, phase, elapsed, details, steps);

        var macroComponent = new JsonObject
        {
            ["id"] = "root",
            ["component"] = "OperationProgress",
            ["title"] = title,
            ["status"] = new JsonObject { ["@path"] = "/progress/status" },
            ["percent"] = new JsonObject { ["@path"] = "/progress/percent" },
            ["phase"] = new JsonObject { ["@path"] = "/progress/phase" },
            ["elapsed"] = new JsonObject { ["@path"] = "/progress/elapsed" },
            ["details"] = new JsonObject { ["@path"] = "/progress/details" },
            ["steps"] = new JsonObject { ["@path"] = "/progress/steps" },
        };
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            macroComponent["subtitle"] = subtitle;
        }

        var createOp = new JsonObject
        {
            ["version"] = A2uiSurfaceEmitter.A2uiVersion,
            ["createSurface"] = new JsonObject
            {
                ["surfaceId"] = surfaceId,
                ["catalogId"] = CodeLens.CatalogId,
                ["components"] = new JsonArray(macroComponent),
                ["dataModel"] = dataModel.DeepClone(),
            },
        };

        var processed = CodeLens.MacroExpander.TransformToTransport([createOp]);
        var (components, _) = A2uiSurfaceStateExtractor.ExtractSurfaceState(processed);
        return (components, dataModel);
    }

    public static JsonObject BuildOperationProgressDataModel(
        string status,
        double percent,
        string? phase,
        string? elapsed,
        IReadOnlyList<(string Label, object Value, string? Hint)>? details = null,
        IReadOnlyList<(string Title, string Status, string? Time, string? Description)>? steps = null)
    {
        var detailArray = new JsonArray();
        if (details is not null)
        {
            foreach (var (label, value, hint) in details)
            {
                var item = new JsonObject
                {
                    ["label"] = label,
                    ["value"] = value switch
                    {
                        int iv => JsonValue.Create(iv),
                        long lv => JsonValue.Create(lv),
                        double dv => JsonValue.Create(dv),
                        _ => JsonValue.Create(value?.ToString() ?? string.Empty),
                    },
                };
                if (!string.IsNullOrWhiteSpace(hint))
                {
                    item["hint"] = hint;
                }

                detailArray.Add(item);
            }
        }

        var stepArray = new JsonArray();
        if (steps is not null)
        {
            foreach (var (stTitle, stStatus, stTime, stDesc) in steps)
            {
                var item = new JsonObject
                {
                    ["title"] = stTitle,
                    ["status"] = stStatus,
                };
                if (!string.IsNullOrWhiteSpace(stTime))
                {
                    item["time"] = stTime;
                }

                if (!string.IsNullOrWhiteSpace(stDesc))
                {
                    item["description"] = stDesc;
                }

                stepArray.Add(item);
            }
        }

        return new JsonObject
        {
            ["progress"] = new JsonObject
            {
                ["status"] = status,
                ["percent"] = Math.Clamp(percent, 0, 100),
                ["phase"] = phase ?? "Processing",
                ["elapsed"] = elapsed ?? string.Empty,
                ["details"] = detailArray,
                ["steps"] = stepArray,
            },
        };
    }

    public CatalogInspectionPayload GetCatalogInspection() => _inspection.Value;

    private static (CatalogProfile Profile, CatalogConfig Config) BuildProfile(
        string alias,
        string catalogPath,
        IReadOnlySet<string> prunedMacros,
        IReadOnlySet<string> serverOnlyMacros,
        IReadOnlyList<MacroDefinition> macros,
        string csharpClassName,
        ILoggerFactory loggerFactory)
    {
        var rawCatalog = new FileSystemCatalogProvider(catalogPath).Load();

        var inferenceComponents = rawCatalog.Components.Keys
            .Where(name => !prunedMacros.Contains(name))
            .ToList();
        var transportComponents = rawCatalog.Components.Keys
            .Where(name => !serverOnlyMacros.Contains(name))
            .ToList();

        var inferenceConfig = new CatalogConfig(
            rawCatalog,
            transformers: [new ComponentPruningTransformer(inferenceComponents)],
            loggerFactory: loggerFactory);
        var transportCatalog = new ComponentPruningTransformer(transportComponents).Transform(rawCatalog);

        var catalog = inferenceConfig.TransformedCatalog;
        var catalogId = catalog.CatalogId;

        var expander = new MacroExpander(
            macros: macros,
            catalogId: catalogId,
            baseCatalogs: [transportCatalog],
            protocolVersion: A2uiSurfaceEmitter.A2uiVersion,
            onError: MacroErrorPolicy.Passthrough,
            loggerFactory: loggerFactory);

        var decompiler = new A2uiExpressDecompilerService(
            catalog,
            protocolVersion: A2uiSurfaceEmitter.A2uiVersion,
            loggerFactory: loggerFactory);

        var capabilities = new JsonObject
        {
            [A2uiSurfaceEmitter.A2uiVersion] = new JsonObject
            {
                ["supportedCatalogIds"] = new JsonArray(catalogId),
            },
        };

        var profile = new CatalogProfile(
            Alias: alias,
            CatalogId: catalogId,
            CatalogPath: catalogPath,
            Catalog: catalog,
            TransportCatalog: transportCatalog,
            MacroExpander: expander,
            DecompilerService: decompiler,
            Capabilities: capabilities,
            CSharpCatalogClassName: csharpClassName);

        return (profile, inferenceConfig);
    }

    private CatalogInspectionPayload BuildCatalogInspection(ILoggerFactory loggerFactory)
    {
        var playgroundInferenceEntry = BuildEntry(
            id: "playground-inference",
            name: "Playground v1.0 (Inference)",
            description: "121 browser primitives + 2 server macros (FlightCard, ProductCard); WeatherReport pruned.",
            catalog: Playground.Catalog,
            generator: Generator,
            capabilities: Playground.Capabilities,
            prunedComponents: PrunedServerMacros.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            macros: PlaygroundMacros.All);

        var playgroundTransportConfig = new CatalogConfig(Playground.TransportCatalog, loggerFactory: loggerFactory);
        var playgroundTransportGenerator = new A2uiGenerator([playgroundTransportConfig], loggerFactory: loggerFactory);
        var playgroundTransportEntry = BuildEntry(
            id: "playground-transport",
            name: "Playground v1.0 (Transport)",
            description: "121 standard A2UI v1.0 primitives delivered to the browser after MacroExpander runs.",
            catalog: Playground.TransportCatalog,
            generator: playgroundTransportGenerator,
            capabilities: Playground.Capabilities,
            prunedComponents: ServerOnlyMacros.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            macros: []);

        var codeLensInferenceEntry = BuildEntry(
            id: "codelens-inference",
            name: "Roslyn CodeLens v1 (Inference)",
            description: "Dev-focused primitives + 5 Roslyn code components + 6 server macros for live .NET analysis.",
            catalog: CodeLens.Catalog,
            generator: Generator,
            capabilities: CodeLens.Capabilities,
            prunedComponents: [],
            macros: CodeLensMacros.All);

        var codeLensTransportConfig = new CatalogConfig(CodeLens.TransportCatalog, loggerFactory: loggerFactory);
        var codeLensTransportGenerator = new A2uiGenerator([codeLensTransportConfig], loggerFactory: loggerFactory);
        var codeLensTransportEntry = BuildEntry(
            id: "codelens-transport",
            name: "Roslyn CodeLens v1 (Transport)",
            description: "CodeLens client primitives delivered to the browser after CodeLensMacroExpander runs.",
            catalog: CodeLens.TransportCatalog,
            generator: codeLensTransportGenerator,
            capabilities: CodeLens.Capabilities,
            prunedComponents: CodeLensMacros.ExpandedMacroNames.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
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
            Catalogs:
            [
                playgroundInferenceEntry,
                playgroundTransportEntry,
                codeLensInferenceEntry,
                codeLensTransportEntry,
                basicEntry,
            ]);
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

    private static string ResolveExportFilePath(
        string? configuredPath,
        string envVarName,
        string fileName,
        string[] relativeRepoSegments,
        string contentRootPath)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            if (!File.Exists(configuredPath))
            {
                throw new FileNotFoundException(
                    $"Configured {envVarName} was not found: '{configuredPath}'.",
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
            fileName);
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
                var candidate = Path.Combine([current.FullName, .. relativeRepoSegments]);
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                current = current.Parent;
            }
        }

        throw new FileNotFoundException(
            $"Could not locate Playground {fileName} at samples/A2UI.Playground/ClientApp/src/a2ui/export/{fileName}. " +
            $"Run 'pnpm catalog:export' in samples/A2UI.Playground/ClientApp or set {envVarName}.");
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
