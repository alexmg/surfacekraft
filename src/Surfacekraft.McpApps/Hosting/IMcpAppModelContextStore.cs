namespace Surfacekraft.McpApps;

/// <summary>
/// Stores bounded guest MCP App model context snapshots (<c>ui/update-model-context</c>) scoped by
/// conversation/session key so subsequent LLM turns can incorporate state edited inside mounted apps.
/// </summary>
public interface IMcpAppModelContextStore
{
    /// <summary>Records or replaces the bounded model context for <paramref name="scopeKey"/> and <paramref name="entry"/>.</summary>
    void Upsert(string scopeKey, McpAppModelContextEntry entry);

    /// <summary>Returns all active, non-expired model context entries for <paramref name="scopeKey"/>.</summary>
    IReadOnlyList<McpAppModelContextEntry> GetEntries(string scopeKey);

    /// <summary>Formats all active model context entries for <paramref name="scopeKey"/> into a concise prompt block, or returns <see langword="null"/> if empty.</summary>
    string? FormatPromptContext(string scopeKey);
}
