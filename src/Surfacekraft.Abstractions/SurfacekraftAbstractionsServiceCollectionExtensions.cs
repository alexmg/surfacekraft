using Microsoft.Extensions.DependencyInjection;

namespace Surfacekraft.Abstractions;

/// <summary>
/// Dependency injection helpers for registering Surfacekraft tool-call argument delta extractor plugins.
/// </summary>
public static class SurfacekraftAbstractionsServiceCollectionExtensions
{
    /// <summary>Registers a custom <see cref="IToolArgsDeltaExtractorFactory"/> plugin.</summary>
    public static IServiceCollection AddSurfacekraftToolArgsDeltaExtractor(
        this IServiceCollection services,
        IToolArgsDeltaExtractorFactory factory)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(factory);
        services.AddSingleton(factory);
        return services;
    }

    /// <summary>Registers a per-stream <see cref="IToolArgsDeltaExtractor"/> factory delegate.</summary>
    public static IServiceCollection AddSurfacekraftToolArgsDeltaExtractor(
        this IServiceCollection services,
        Func<IToolArgsDeltaExtractor> factory)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(factory);
        services.AddSingleton<IToolArgsDeltaExtractorFactory>(new DelegateToolArgsDeltaExtractorFactory(factory));
        return services;
    }

    /// <summary>
    /// Registers a stateless, AOT-safe <see cref="IToolArgsDeltaExtractor"/> plugin for raw provider updates
    /// assignable to <typeparamref name="TRaw"/>.
    /// </summary>
    public static IServiceCollection AddSurfacekraftToolArgsDeltaExtractor<TRaw>(
        this IServiceCollection services,
        Func<TRaw, ToolArgsDeltaContent?> extractor)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(extractor);

        var instance = ToolArgsDeltaExtractorBuilder.For(extractor);
        services.AddSingleton<IToolArgsDeltaExtractorFactory>(new DelegateToolArgsDeltaExtractorFactory(() => instance));
        return services;
    }

    /// <summary>
    /// Registers a stateless, AOT-safe <see cref="IToolArgsDeltaExtractor"/> plugin for raw provider updates
    /// assignable to <typeparamref name="TRaw"/> returning zero or more deltas.
    /// </summary>
    public static IServiceCollection AddSurfacekraftToolArgsDeltaExtractor<TRaw>(
        this IServiceCollection services,
        Func<TRaw, IEnumerable<ToolArgsDeltaContent>> extractor)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(extractor);

        var instance = ToolArgsDeltaExtractorBuilder.ForMany(extractor);
        services.AddSingleton<IToolArgsDeltaExtractorFactory>(new DelegateToolArgsDeltaExtractorFactory(() => instance));
        return services;
    }
}
