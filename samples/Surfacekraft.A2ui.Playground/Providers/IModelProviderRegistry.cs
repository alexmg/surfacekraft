using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Playground.Providers;

public interface IModelProviderRegistry
{
    ModelProviderRegistrySnapshot GetRegistrySnapshot();
    ModelCatalogSnapshot GetModelsSnapshot();
    ModelProviderSnapshot GetProviderSnapshot(string id);

    Task<ModelProviderSnapshot> AddProviderAsync(
        ModelProviderUpsertRequest request,
        CancellationToken cancellationToken = default);

    Task<ModelProviderSnapshot> UpdateProviderAsync(
        string id,
        ModelProviderUpsertRequest request,
        CancellationToken cancellationToken = default);

    Task<ModelProviderSnapshot> PatchProviderAsync(
        string id,
        ModelProviderPatchRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteProviderAsync(
        string id,
        CancellationToken cancellationToken = default);

    Task<ModelProviderSnapshot> SetDefaultProviderAsync(
        string id,
        CancellationToken cancellationToken = default);

    Task<ModelProviderTestResult> TestConnectionAsync(
        ModelProviderUpsertRequest request,
        string? existingProviderId = null,
        CancellationToken cancellationToken = default);

    IChatClient ResolveChatClient(string? requestedProviderId, out ModelProviderSnapshot? resolvedProvider);

    string ResolveEffectiveModelLabel(string? requestedProviderId);
}
