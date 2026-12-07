using System.Text.RegularExpressions;

namespace Surfacekraft.A2ui.AgentSdk.Parser;

/// <summary>
/// Options configuring <see cref="ResponseBlockTokenizer"/> for a specific inference format.
/// </summary>
internal sealed class BlockTokenizerOptions
{
    public required Regex OpenTagPattern { get; init; }
    public required Regex CloseTagPattern { get; init; }
    public required Regex PayloadStartPattern { get; init; }
    public IReadOnlySet<char> StringDelimiters { get; init; } = new HashSet<char> { '"' };
    public bool SupportRawStringPrefix { get; init; }
    public IReadOnlyList<string> SingleLineComments { get; init; } = [];
    public IReadOnlyList<(string Open, string Close)> BlockComments { get; init; } = [];
    public bool StripAdjacentBackticksAroundTags { get; init; }
}
