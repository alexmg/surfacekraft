using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Prompt;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats;

/// <summary>
/// Bundles prompt generation, response parsing, streaming, and decompilation
/// for one inference format, bound to a list of <see cref="A2uiCatalog"/>s.
/// </summary>
public abstract class InferenceFormat
{
    /// <summary>
    /// Gets the catalogs bound to this inference format.
    /// </summary>
    public abstract IReadOnlyList<A2uiCatalog> Catalogs { get; }

    /// <summary>
    /// Gets the prompt generator configured for this inference format.
    /// </summary>
    public abstract PromptGenerator PromptGenerator { get; }

    /// <summary>
    /// Gets a parser instance for this inference format.
    /// </summary>
    public virtual FormatParser Parser => CreateParser();

    /// <summary>
    /// Gets a value indicating whether this inference format supports incremental streaming.
    /// </summary>
    public virtual bool SupportsStreaming => true;

    /// <summary>
    /// Creates a new <see cref="FormatParser"/> configured for this format.
    /// </summary>
    /// <returns>A new parser instance bound to <see cref="Catalogs"/>.</returns>
    public abstract FormatParser CreateParser();

    /// <summary>
    /// Opens a streaming response parser for incremental LLM output.
    /// </summary>
    /// <param name="state">Optional existing renderer state to validate and update incrementally.</param>
    /// <returns>A <see cref="ResponseStream"/> configured for wrapped responses.</returns>
    public virtual ResponseStream CreateResponseStream(RendererState? state = null) =>
        CreateParser().OpenStream(wrapped: true, state: state);

    /// <summary>
    /// Decompiles A2UI JSON messages into the format's prompt representation.
    /// </summary>
    /// <param name="messages">The A2UI protocol messages to decompile.</param>
    /// <returns>The formatted representation of <paramref name="messages"/>.</returns>
    public abstract string Decompile(IEnumerable<JsonObject> messages);
}
