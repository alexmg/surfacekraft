using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats;

/// <summary>
/// Factory that creates an <see cref="InferenceFormat"/> bound to a list of <see cref="A2uiCatalog"/>s.
/// </summary>
public abstract class InferenceFormatFactory
{
    /// <summary>
    /// Creates an <see cref="InferenceFormat"/> bound to the specified catalogs and optional few-shot examples.
    /// </summary>
    /// <param name="catalogs">The catalogs to bind to the created format.</param>
    /// <param name="examples">Optional conversation-turn examples represented as A2UI message sequences.</param>
    /// <returns>A configured <see cref="InferenceFormat"/> instance.</returns>
    public abstract InferenceFormat CreateFormat(
        IReadOnlyList<A2uiCatalog> catalogs,
        IReadOnlyList<IReadOnlyList<JsonObject>>? examples = null);

    /// <summary>
    /// Creates an <see cref="InferenceFormat"/> bound to the specified catalogs and optional agent-callable functions.
    /// </summary>
    /// <param name="catalogs">The catalogs to bind to the created format.</param>
    /// <param name="agentConnectedFunctions">Optional agent-callable function configuration.</param>
    /// <returns>A configured <see cref="InferenceFormat"/> instance.</returns>
    public virtual InferenceFormat Create(
        IReadOnlyList<A2uiCatalog> catalogs,
        AgentCallableFunctions? agentConnectedFunctions = null) =>
        CreateFormat(catalogs);

    /// <summary>
    /// Creates an <see cref="InferenceFormat"/> bound to the specified catalogs and optional few-shot examples.
    /// </summary>
    /// <param name="catalogs">The catalogs to bind to the created format.</param>
    /// <param name="examples">Optional conversation-turn examples represented as A2UI message sequences.</param>
    /// <returns>A configured <see cref="InferenceFormat"/> instance.</returns>
    public virtual InferenceFormat Create(
        IReadOnlyList<A2uiCatalog> catalogs,
        IReadOnlyList<IReadOnlyList<JsonObject>>? examples) =>
        CreateFormat(catalogs, examples);
}
