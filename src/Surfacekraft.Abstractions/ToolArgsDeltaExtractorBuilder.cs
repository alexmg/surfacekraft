using Microsoft.Extensions.AI;

namespace Surfacekraft.Abstractions;

/// <summary>
/// Native AOT–safe, zero-reflection fluent builder for registering strongly-typed provider
/// <see cref="IToolArgsDeltaExtractor"/> plugins against <see cref="ChatResponseUpdate.RawRepresentation"/>
/// without requiring vendor-specific Surfacekraft NuGet packages.
/// </summary>
public static class ToolArgsDeltaExtractorBuilder
{
    /// <summary>
    /// Creates a stateless <see cref="IToolArgsDeltaExtractor"/> handling <typeparamref name="TRaw"/>
    /// raw representations that yield at most one <see cref="ToolArgsDeltaContent"/>.
    /// </summary>
    public static IToolArgsDeltaExtractor For<TRaw>(Func<TRaw, ToolArgsDeltaContent?> extractor)
    {
        ArgumentNullException.ThrowIfNull(extractor);
        return new StatelessExtractor<TRaw>(raw =>
        {
            var item = extractor(raw);
            return item is not null ? [item] : [];
        });
    }

    /// <summary>
    /// Creates a stateless <see cref="IToolArgsDeltaExtractor"/> handling <typeparamref name="TRaw"/>
    /// raw representations that yield zero or more <see cref="ToolArgsDeltaContent"/> items.
    /// </summary>
    public static IToolArgsDeltaExtractor ForMany<TRaw>(Func<TRaw, IEnumerable<ToolArgsDeltaContent>> extractor)
    {
        ArgumentNullException.ThrowIfNull(extractor);
        return new StatelessExtractor<TRaw>(extractor);
    }

    /// <summary>
    /// Starts a stateful builder with per-stream state initialized by <paramref name="stateFactory"/>
    /// (for multi-frame streaming protocols such as Anthropic <c>content_block_start</c> / <c>input_json_delta</c>
    /// / <c>content_block_stop</c> or AWS Bedrock <c>contentBlockStart</c> / <c>contentBlockDelta</c>).
    /// </summary>
    public static StatefulBuilder<TState> CreateState<TState>(Func<TState> stateFactory)
    {
        ArgumentNullException.ThrowIfNull(stateFactory);
        return new StatefulBuilder<TState>(stateFactory);
    }

    /// <summary>
    /// Starts a stateful builder with a default-constructed <typeparamref name="TState"/> per stream.
    /// </summary>
    public static StatefulBuilder<TState> CreateState<TState>() where TState : new() =>
        new(static () => new TState());

    /// <summary>Fluent builder for stateful per-stream <see cref="IToolArgsDeltaExtractor"/> adapters.</summary>
    public sealed class StatefulBuilder<TState>
    {
        private readonly Func<TState> _stateFactory;
        private readonly List<(Func<object, bool> Predicate, Func<TState, object, IEnumerable<ToolArgsDeltaContent>> Handler)> _handlers = [];

        internal StatefulBuilder(Func<TState> stateFactory)
        {
            _stateFactory = stateFactory;
        }

        /// <summary>Registers a handler for raw representations assignable to <typeparamref name="TRaw"/> returning a single optional delta.</summary>
        public StatefulBuilder<TState> On<TRaw>(Func<TState, TRaw, ToolArgsDeltaContent?> handler)
        {
            ArgumentNullException.ThrowIfNull(handler);
            _handlers.Add((
                static raw => raw is TRaw,
                (state, raw) =>
                {
                    var item = handler(state, (TRaw)raw);
                    return item is not null ? [item] : [];
                }));
            return this;
        }

        /// <summary>Registers a handler for raw representations assignable to <typeparamref name="TRaw"/> returning zero or more deltas.</summary>
        public StatefulBuilder<TState> OnMany<TRaw>(Func<TState, TRaw, IEnumerable<ToolArgsDeltaContent>> handler)
        {
            ArgumentNullException.ThrowIfNull(handler);
            _handlers.Add((
                static raw => raw is TRaw,
                (state, raw) => handler(state, (TRaw)raw)));
            return this;
        }

        /// <summary>Builds a single per-stream <see cref="IToolArgsDeltaExtractor"/> instance.</summary>
        public IToolArgsDeltaExtractor Build() =>
            new StatefulExtractor<TState>(_stateFactory(), [.. _handlers]);

        /// <summary>Builds an <see cref="IToolArgsDeltaExtractorFactory"/> creating an isolated stateful extractor per stream.</summary>
        public IToolArgsDeltaExtractorFactory BuildFactory()
        {
            var handlersSnapshot = _handlers.ToArray();
            var stateFactory = _stateFactory;
            return new DelegateToolArgsDeltaExtractorFactory(() =>
                new StatefulExtractor<TState>(stateFactory(), handlersSnapshot));
        }
    }

    private sealed class StatelessExtractor<TRaw>(Func<TRaw, IEnumerable<ToolArgsDeltaContent>> handler)
        : IToolArgsDeltaExtractor
    {
        public bool CanExtract(ChatResponseUpdate update) => update.RawRepresentation is TRaw;

        public IEnumerable<ToolArgsDeltaContent> Extract(ChatResponseUpdate update) =>
            update.RawRepresentation is TRaw typed ? handler(typed) : [];
    }

    private sealed class StatefulExtractor<TState>(
        TState state,
        (Func<object, bool> Predicate, Func<TState, object, IEnumerable<ToolArgsDeltaContent>> Handler)[] handlers)
        : IToolArgsDeltaExtractor
    {
        public bool CanExtract(ChatResponseUpdate update)
        {
            if (update.RawRepresentation is not { } raw)
            {
                return false;
            }

            foreach (var (predicate, _) in handlers)
            {
                if (predicate(raw))
                {
                    return true;
                }
            }

            return false;
        }

        public IEnumerable<ToolArgsDeltaContent> Extract(ChatResponseUpdate update)
        {
            if (update.RawRepresentation is not { } raw)
            {
                yield break;
            }

            foreach (var (predicate, handler) in handlers)
            {
                if (!predicate(raw))
                {
                    continue;
                }

                foreach (var item in handler(state, raw))
                {
                    yield return item;
                }

                yield break;
            }
        }
    }
}
