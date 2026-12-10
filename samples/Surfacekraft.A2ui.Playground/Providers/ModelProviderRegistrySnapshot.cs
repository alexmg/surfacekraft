namespace Surfacekraft.A2ui.Playground.Providers;

public sealed record ModelProviderRegistrySnapshot(
    string ConfigPath,
    string? DefaultProviderId,
    IReadOnlyList<ModelProviderSnapshot> Providers);
