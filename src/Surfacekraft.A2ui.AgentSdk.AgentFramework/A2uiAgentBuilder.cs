using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.AgentFramework;

/// <summary>
/// Fluent builder for configuring A2UI catalogs, version, schema modifiers, and prompt options
/// and generating an agent system prompt via <see cref="A2uiSchemaManager"/>.
/// </summary>
public sealed class A2uiAgentBuilder
{
    private readonly List<CatalogConfig> _catalogs = [];
    private readonly List<Func<JsonObject, JsonObject>> _schemaModifiers = [];
    private readonly List<string> _allowedComponents = [];
    private readonly List<string> _allowedMessages = [];

    private A2uiVersion _a2uiVersion = A2uiVersion.V09;
    private string _roleDescription = string.Empty;
    private string _workflowDescription = string.Empty;
    private string _uiDescription = string.Empty;
    private JsonObject? _clientUiCapabilities;
    private bool _acceptsInlineCatalogs;
    private bool _includeSchema;
    private bool _includeExamples;
    private bool _validateExamples;

    /// <summary>Sets the target A2UI protocol version (defaults to <see cref="A2uiVersion.V09"/>).</summary>
    public A2uiAgentBuilder WithA2uiVersion(A2uiVersion a2uiVersion)
    {
        _a2uiVersion = a2uiVersion;
        return this;
    }

    /// <summary>Appends a <see cref="CatalogConfig"/> to the builder.</summary>
    public A2uiAgentBuilder WithCatalog(CatalogConfig catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalogs.Add(catalog);
        return this;
    }

    /// <summary>Replaces the configured catalogs with <paramref name="catalogs"/>.</summary>
    public A2uiAgentBuilder WithCatalogs(IEnumerable<CatalogConfig> catalogs)
    {
        ArgumentNullException.ThrowIfNull(catalogs);
        _catalogs.Clear();
        _catalogs.AddRange(catalogs);
        return this;
    }

    /// <summary>Appends a schema modifier callback applied when generating schemas.</summary>
    public A2uiAgentBuilder WithSchemaModifier(Func<JsonObject, JsonObject> schemaModifier)
    {
        ArgumentNullException.ThrowIfNull(schemaModifier);
        _schemaModifiers.Add(schemaModifier);
        return this;
    }

    /// <summary>Replaces the configured schema modifiers with <paramref name="schemaModifiers"/>.</summary>
    public A2uiAgentBuilder WithSchemaModifiers(IEnumerable<Func<JsonObject, JsonObject>> schemaModifiers)
    {
        ArgumentNullException.ThrowIfNull(schemaModifiers);
        _schemaModifiers.Clear();
        _schemaModifiers.AddRange(schemaModifiers);
        return this;
    }

    /// <summary>Sets the agent role description included in the generated system prompt.</summary>
    public A2uiAgentBuilder WithRoleDescription(string roleDescription)
    {
        _roleDescription = roleDescription ?? string.Empty;
        return this;
    }

    /// <summary>Sets the workflow description included in the generated system prompt.</summary>
    public A2uiAgentBuilder WithWorkflowDescription(string workflowDescription)
    {
        _workflowDescription = workflowDescription ?? string.Empty;
        return this;
    }

    /// <summary>Sets the UI description included in the generated system prompt.</summary>
    public A2uiAgentBuilder WithUiDescription(string uiDescription)
    {
        _uiDescription = uiDescription ?? string.Empty;
        return this;
    }

    /// <summary>Sets a deep clone of the client UI capabilities JSON object used to select catalogs.</summary>
    public A2uiAgentBuilder WithClientUiCapabilities(JsonObject? clientUiCapabilities)
    {
        _clientUiCapabilities = clientUiCapabilities is null
            ? null
            : (JsonObject)clientUiCapabilities.DeepClone();
        return this;
    }

    /// <summary>Appends a component name to the allowed-components filter.</summary>
    public A2uiAgentBuilder WithAllowedComponent(string allowedComponent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(allowedComponent);
        _allowedComponents.Add(allowedComponent);
        return this;
    }

    /// <summary>Replaces the allowed-components filter with <paramref name="allowedComponents"/>.</summary>
    public A2uiAgentBuilder WithAllowedComponents(IEnumerable<string> allowedComponents)
    {
        ArgumentNullException.ThrowIfNull(allowedComponents);
        _allowedComponents.Clear();
        _allowedComponents.AddRange(allowedComponents);
        return this;
    }

    /// <summary>Appends a message name to the allowed-messages filter.</summary>
    public A2uiAgentBuilder WithAllowedMessage(string allowedMessage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(allowedMessage);
        _allowedMessages.Add(allowedMessage);
        return this;
    }

    /// <summary>Replaces the allowed-messages filter with <paramref name="allowedMessages"/>.</summary>
    public A2uiAgentBuilder WithAllowedMessages(IEnumerable<string> allowedMessages)
    {
        ArgumentNullException.ThrowIfNull(allowedMessages);
        _allowedMessages.Clear();
        _allowedMessages.AddRange(allowedMessages);
        return this;
    }

    /// <summary>Sets whether inline catalogs advertised by client capabilities are accepted.</summary>
    public A2uiAgentBuilder WithAcceptsInlineCatalogs(bool acceptsInlineCatalogs = true)
    {
        _acceptsInlineCatalogs = acceptsInlineCatalogs;
        return this;
    }

    /// <summary>Sets whether the A2UI JSON schema is embedded in the generated system prompt.</summary>
    public A2uiAgentBuilder WithIncludeSchema(bool includeSchema = true)
    {
        _includeSchema = includeSchema;
        return this;
    }

    /// <summary>Sets whether catalog examples are embedded in the generated system prompt.</summary>
    public A2uiAgentBuilder WithIncludeExamples(bool includeExamples = true)
    {
        _includeExamples = includeExamples;
        return this;
    }

    /// <summary>Sets whether embedded examples are validated against the catalog schema when building the prompt.</summary>
    public A2uiAgentBuilder WithValidateExamples(bool validateExamples = true)
    {
        _validateExamples = validateExamples;
        return this;
    }

    /// <summary>
    /// Builds the A2UI agent system prompt from the configured catalogs, descriptions, and options.
    /// </summary>
    public string BuildSystemPrompt() =>
        string.IsNullOrWhiteSpace(_roleDescription)
            ? throw new InvalidOperationException("Role description is required.")
            : BuildSchemaManager().GenerateSystemPrompt(
                roleDescription: _roleDescription,
                workflowDescription: _workflowDescription,
                uiDescription: _uiDescription,
                clientUiCapabilities: _clientUiCapabilities,
                allowedComponents: _allowedComponents,
                allowedMessages: _allowedMessages,
                includeSchema: _includeSchema,
                includeExamples: _includeExamples,
                validateExamples: _validateExamples);

    internal A2uiVersion GetA2uiVersion() => _a2uiVersion;

    internal IReadOnlyList<CatalogConfig> GetCatalogs() => _catalogs.AsReadOnly();

    internal IReadOnlyList<Func<JsonObject, JsonObject>> GetSchemaModifiers() => _schemaModifiers.AsReadOnly();

    internal string GetRoleDescription() => _roleDescription;

    internal string GetWorkflowDescription() => _workflowDescription;

    internal string GetUiDescription() => _uiDescription;

    internal JsonObject? GetClientUiCapabilities() => _clientUiCapabilities is null
        ? null
        : (JsonObject)_clientUiCapabilities.DeepClone();

    internal IReadOnlyList<string> GetAllowedComponents() => _allowedComponents.AsReadOnly();

    internal IReadOnlyList<string> GetAllowedMessages() => _allowedMessages.AsReadOnly();

    internal bool GetAcceptsInlineCatalogs() => _acceptsInlineCatalogs;

    internal bool GetIncludeSchema() => _includeSchema;

    internal bool GetIncludeExamples() => _includeExamples;

    internal bool GetValidateExamples() => _validateExamples;

    internal A2uiSchemaManager BuildSchemaManager()
    {
        EnsureCatalogsConfigured();
        return new A2uiSchemaManager(
            _a2uiVersion,
            catalogs: _catalogs,
            acceptsInlineCatalogs: _acceptsInlineCatalogs,
            schemaModifiers: _schemaModifiers);
    }

    private void EnsureCatalogsConfigured()
    {
        if (_catalogs.Count == 0)
        {
            throw new InvalidOperationException("At least one catalog is required.");
        }
    }
}
