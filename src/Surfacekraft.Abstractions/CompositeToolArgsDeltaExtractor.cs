using Microsoft.Extensions.AI;

namespace Surfacekraft.Abstractions;

/// <summary>
/// Composes multiple <see cref="IToolArgsDeltaExtractor"/> plugins for a single streaming run,
/// always forwarding any <see cref="ToolArgsDeltaContent"/> items already present in
/// <see cref="ChatResponseUpdate.Contents"/> and dispatching <see cref="ChatResponseUpdate.RawRepresentation"/>
/// to the first matching extractor.
/// </summary>
public sealed class CompositeToolArgsDeltaExtractor : IToolArgsDeltaExtractor
{
    private readonly IReadOnlyList<IToolArgsDeltaExtractor> _extractors;

    /// <summary>Initializes a new <see cref="CompositeToolArgsDeltaExtractor"/> over <paramref name="extractors"/>.</summary>
    public CompositeToolArgsDeltaExtractor(IEnumerable<IToolArgsDeltaExtractor> extractors)
    {
        ArgumentNullException.ThrowIfNull(extractors);
        _extractors = extractors.Where(static e => e is not null).ToList();
    }

    /// <summary>
    /// Creates a new per-stream <see cref="CompositeToolArgsDeltaExtractor"/> by instantiating each
    /// factory in <paramref name="factories"/> and optionally appending <see cref="JsonElementToolArgsDeltaExtractor"/>.
    /// </summary>
    public static CompositeToolArgsDeltaExtractor FromFactories(
        IEnumerable<IToolArgsDeltaExtractorFactory> factories,
        bool includeJsonElementFallback = true)
    {
        ArgumentNullException.ThrowIfNull(factories);

        var instances = new List<IToolArgsDeltaExtractor>();
        foreach (var factory in factories)
        {
            if (factory is not null)
            {
                instances.Add(factory.Create());
            }
        }

        if (includeJsonElementFallback)
        {
            instances.Add(new JsonElementToolArgsDeltaExtractor());
        }

        return new CompositeToolArgsDeltaExtractor(instances);
    }

    /// <inheritdoc />
    public bool CanExtract(ChatResponseUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);

        foreach (var content in update.Contents)
        {
            if (content is ToolArgsDeltaContent)
            {
                return true;
            }
        }

        foreach (var extractor in _extractors)
        {
            if (extractor.CanExtract(update))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public IEnumerable<ToolArgsDeltaContent> Extract(ChatResponseUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);

        var yieldedDirect = false;
        foreach (var content in update.Contents)
        {
            if (content is ToolArgsDeltaContent direct)
            {
                yieldedDirect = true;
                yield return direct;
            }
        }

        if (yieldedDirect)
        {
            yield break;
        }

        foreach (var extractor in _extractors)
        {
            if (!extractor.CanExtract(update))
            {
                continue;
            }

            foreach (var delta in extractor.Extract(update))
            {
                yield return delta;
            }

            yield break;
        }
    }
}
