namespace Surfacekraft.Abstractions;

/// <summary>
/// <see cref="IToolArgsDeltaExtractorFactory"/> backed by a caller-supplied delegate.
/// </summary>
public sealed class DelegateToolArgsDeltaExtractorFactory(Func<IToolArgsDeltaExtractor> factory)
    : IToolArgsDeltaExtractorFactory
{
    private readonly Func<IToolArgsDeltaExtractor> _factory =
        factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc />
    public IToolArgsDeltaExtractor Create() =>
        _factory() ?? throw new InvalidOperationException("Tool-args delta extractor factory returned null.");
}
