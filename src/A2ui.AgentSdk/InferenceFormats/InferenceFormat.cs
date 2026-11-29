using System.Text.Json.Nodes;
using A2ui.AgentSdk.Parser;
using A2ui.AgentSdk.Prompt;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Utils;

namespace A2ui.AgentSdk.InferenceFormats;

/// <summary>
/// Bundles prompt generation, response parsing, streaming, and decompilation
/// for one inference format, bound to a list of <see cref="A2uiCatalog"/>s.
/// </summary>
public abstract class InferenceFormat
{
    public abstract IReadOnlyList<A2uiCatalog> Catalogs { get; }
    public abstract PromptGenerator PromptGenerator { get; }
    public virtual FormatParser Parser => CreateParser();
    public virtual bool SupportsStreaming => true;

    public abstract FormatParser CreateParser();

    public virtual ResponseStream CreateResponseStream(RendererState? state = null) =>
        CreateParser().OpenStream(wrapped: true, state: state);

    /// <summary>
    /// Decompiles A2UI JSON messages into the format's prompt representation.
    /// </summary>
    public abstract string Decompile(IEnumerable<JsonObject> messages);
}

/// <summary>
/// Factory that creates an <see cref="InferenceFormat"/> bound to a list of <see cref="A2uiCatalog"/>s.
/// </summary>
public abstract class InferenceFormatFactory
{
    public abstract InferenceFormat CreateFormat(
        IReadOnlyList<A2uiCatalog> catalogs,
        IReadOnlyList<IReadOnlyList<JsonObject>>? examples = null);

    public virtual InferenceFormat Create(
        IReadOnlyList<A2uiCatalog> catalogs,
        AgentCallableFunctions? agentConnectedFunctions = null) =>
        CreateFormat(catalogs);

    public virtual InferenceFormat Create(
        IReadOnlyList<A2uiCatalog> catalogs,
        IReadOnlyList<IReadOnlyList<JsonObject>>? examples) =>
        CreateFormat(catalogs, examples);
}
