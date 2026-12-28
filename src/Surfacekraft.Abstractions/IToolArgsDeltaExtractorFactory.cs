namespace Surfacekraft.Abstractions;

/// <summary>
/// Creates an isolated per-stream <see cref="IToolArgsDeltaExtractor"/> instance so provider streaming state
/// (such as tool-call index or item-ID maps) never leaks across concurrent requests.
/// </summary>
public interface IToolArgsDeltaExtractorFactory
{
    /// <summary>Creates a new <see cref="IToolArgsDeltaExtractor"/> instance for a single streaming run.</summary>
    IToolArgsDeltaExtractor Create();
}
