namespace Surfacekraft.A2ui.Playground.Providers;

public sealed record ModelCatalogSnapshot(
    string DefaultModel,
    IReadOnlyList<ModelChoiceSnapshot> Models);
