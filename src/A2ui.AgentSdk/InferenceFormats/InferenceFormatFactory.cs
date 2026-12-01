using System.Text.Json.Nodes;
using A2ui.AgentSdk.Schema;
using A2ui.AgentSdk.Utils;

namespace A2ui.AgentSdk.InferenceFormats;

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
