using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// An <see cref="IInferenceStrategy"/> that manages A2UI protocol and catalog schemas and renders system prompts.
/// </summary>
public sealed class A2uiSchemaManager : IInferenceStrategy
{
    private readonly A2uiVersion _version;
    private readonly bool _acceptsInlineCatalogs;
    private readonly List<A2uiCatalog> _supportedCatalogs = [];
    private readonly Dictionary<string, string?> _catalogExamplePaths = new(StringComparer.Ordinal);
    private readonly List<Func<JsonObject, JsonObject>> _schemaModifiers = [];
    private readonly JsonObject _serverToClientSchema;
    private readonly JsonObject _commonTypesSchema;

    /// <summary>
    /// Initializes a new instance of <see cref="A2uiSchemaManager"/> for the given protocol version and catalogs.
    /// </summary>
    public A2uiSchemaManager(
        A2uiVersion version,
        IReadOnlyList<CatalogConfig>? catalogs = null,
        bool acceptsInlineCatalogs = false,
        IReadOnlyList<Func<JsonObject, JsonObject>>? schemaModifiers = null)
    {
        _version = version;
        _acceptsInlineCatalogs = acceptsInlineCatalogs;
        if (schemaModifiers is not null)
        {
            _schemaModifiers.AddRange(schemaModifiers);
        }

        _serverToClientSchema = ApplyModifiers(
            SchemaResourceLoader.LoadFromBundledResource(version.Value(), version.ServerToClientSchemaFile()));
        _commonTypesSchema = version.CommonTypesSchemaFile() is { } commonFile
            ? ApplyModifiers(SchemaResourceLoader.LoadFromBundledResource(version.Value(), commonFile))
            : new JsonObject();

        foreach (var config in catalogs ?? [])
        {
            var catalogSchema = ApplyModifiers(config.Provider.Load());
            var catalog = new A2uiCatalog(_version, config.Name, _serverToClientSchema, _commonTypesSchema, catalogSchema);
            _supportedCatalogs.Add(catalog);
            _catalogExamplePaths[catalog.CatalogId] = config.ExamplesPath;
        }
    }

    /// <summary>
    /// Gets a value indicating whether inline catalogs supplied by client capabilities are accepted.
    /// </summary>
    public bool AcceptsInlineCatalogs => _acceptsInlineCatalogs;

    /// <summary>
    /// Gets the identifiers of all agent-supported catalogs.
    /// </summary>
    public IReadOnlyList<string> SupportedCatalogIds => _supportedCatalogs.Select(c => c.CatalogId).ToList();

    /// <summary>
    /// Selects and optionally prunes a catalog matching the provided client UI capabilities.
    /// </summary>
    public A2uiCatalog GetSelectedCatalog(
        JsonObject? clientUiCapabilities = null,
        IReadOnlyList<string>? allowedComponents = null,
        IReadOnlyList<string>? allowedMessages = null) =>
        SelectCatalog(clientUiCapabilities).WithPruning(allowedComponents, allowedMessages);

    /// <summary>
    /// Loads formatted example payloads associated with <paramref name="catalog"/>, optionally validating them.
    /// </summary>
    public string LoadExamples(A2uiCatalog catalog, bool validate = false) =>
        _catalogExamplePaths.TryGetValue(catalog.CatalogId, out var path)
            ? catalog.LoadExamples(path, validate)
            : string.Empty;

    /// <inheritdoc />
    public string GenerateSystemPrompt(
        string roleDescription,
        string workflowDescription = "",
        string uiDescription = "",
        JsonObject? clientUiCapabilities = null,
        IReadOnlyList<string>? allowedComponents = null,
        IReadOnlyList<string>? allowedMessages = null,
        bool includeSchema = false,
        bool includeExamples = false,
        bool validateExamples = false)
    {
        var parts = new List<string> { roleDescription };
        var workflow = string.IsNullOrWhiteSpace(workflowDescription)
            ? A2uiConstants.DefaultWorkflowRules
            : $"{A2uiConstants.DefaultWorkflowRules}\n{workflowDescription}";
        parts.Add($"## Workflow Description:\n{workflow}");

        if (!string.IsNullOrWhiteSpace(uiDescription))
        {
            parts.Add($"## UI Description:\n{uiDescription}");
        }

        var selectedCatalog = GetSelectedCatalog(clientUiCapabilities, allowedComponents, allowedMessages);
        if (includeSchema)
        {
            parts.Add(selectedCatalog.RenderAsLlmInstructions());
        }

        if (includeExamples)
        {
            var examples = LoadExamples(selectedCatalog, validateExamples);
            if (!string.IsNullOrWhiteSpace(examples))
            {
                parts.Add($"### Examples:\n{examples}");
            }
        }

        return string.Join("\n\n", parts);
    }

    private JsonObject ApplyModifiers(JsonObject schema)
    {
        var current = (JsonObject)schema.DeepClone();
        foreach (var modifier in _schemaModifiers)
        {
            current = modifier(current);
        }

        return current;
    }

    private A2uiCatalog SelectCatalog(JsonObject? clientUiCapabilities)
    {
        if (_supportedCatalogs.Count == 0)
        {
            throw new InvalidOperationException("No supported catalogs found.");
        }

        if (clientUiCapabilities is null)
        {
            return _supportedCatalogs[0];
        }

        var inlineCatalogs = (clientUiCapabilities[A2uiConstants.InlineCatalogsKey] as JsonArray)?
            .OfType<JsonObject>()
            .ToList() ?? [];
        var clientSupported = (clientUiCapabilities[A2uiConstants.SupportedCatalogIdsKey] as JsonArray)?
            .Select(n => n?.GetValue<string>())
            .OfType<string>()
            .ToList() ?? [];

        if (!_acceptsInlineCatalogs && inlineCatalogs.Count > 0)
        {
            throw new InvalidOperationException(
                $"Inline catalog '{A2uiConstants.InlineCatalogsKey}' is provided in client UI capabilities. However, the agent does not accept inline catalogs.");
        }

        if (inlineCatalogs.Count > 0)
        {
            var baseCatalog = _supportedCatalogs[0];
            if (clientSupported.Count > 0)
            {
                var map = _supportedCatalogs.ToDictionary(c => c.CatalogId, StringComparer.Ordinal);
                foreach (var candidate in clientSupported)
                {
                    if (map.TryGetValue(candidate, out var found))
                    {
                        baseCatalog = found;
                        break;
                    }
                }
            }

            var merged = (JsonObject)baseCatalog.CatalogSchema.DeepClone();
            var mergedComponents = merged[A2uiConstants.CatalogComponentsKey] as JsonObject ?? new JsonObject();
            foreach (var inlineCatalog in inlineCatalogs)
            {
                var modifiedInline = ApplyModifiers(inlineCatalog);
                if (modifiedInline[A2uiConstants.CatalogComponentsKey] is JsonObject inlineComponents)
                {
                    foreach (var kv in inlineComponents)
                    {
                        mergedComponents[kv.Key] = kv.Value?.DeepClone();
                    }
                }
            }

            merged[A2uiConstants.CatalogComponentsKey] = mergedComponents;
            return new A2uiCatalog(_version, A2uiConstants.InlineCatalogName, _serverToClientSchema, _commonTypesSchema, merged);
        }

        if (clientSupported.Count == 0)
        {
            return _supportedCatalogs[0];
        }

        var supportedMap = _supportedCatalogs.ToDictionary(c => c.CatalogId, StringComparer.Ordinal);
        foreach (var id in clientSupported)
        {
            if (supportedMap.TryGetValue(id, out var found))
            {
                return found;
            }
        }

        throw new InvalidOperationException(
            $"No client-supported catalog found on the agent side. Agent-supported catalogs are: [{string.Join(", ", _supportedCatalogs.Select(c => c.CatalogId))}]");
    }
}
