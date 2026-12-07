using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Schema;

internal static class CatalogProviderHelpers
{
    public static A2uiCatalog LoadCatalogDocument(
        JsonObject document,
        string? protocolVersion,
        string? catalogId,
        string source)
    {
        var settledId = SettleCatalogId(document, catalogId, source);
        var settledVersion = SettleProtocolVersion(document, protocolVersion, source);
        try
        {
            var copy = (JsonObject)document.DeepClone();
            copy["catalogId"] = settledId;
            return A2uiCatalog.FromJson(
                catalogSchema: copy,
                protocolVersion: settledVersion.CanonicalValue(),
                catalogId: settledId);
        }
        catch (A2uiCatalogError)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new A2uiCatalogError($"Failed to load catalog from {source}: {ex.Message}", innerException: ex);
        }
    }

    private static string SettleCatalogId(
        JsonObject document,
        string? providerId,
        string source)
    {
        if (providerId is not null && string.IsNullOrEmpty(providerId))
        {
            throw new A2uiCatalogError("Provider 'catalog_id' must be a non-empty string.");
        }

        if (document.TryGetPropertyValue("catalogId", out var declaredNode) && declaredNode is not null)
        {
            if (declaredNode is not JsonValue val || !val.TryGetValue<string>(out var declared) || string.IsNullOrEmpty(declared))
            {
                throw new A2uiCatalogError($"{source} declares a 'catalogId' that is not a non-empty string.");
            }

            if (providerId is not null && !string.Equals(declared, providerId, StringComparison.Ordinal))
            {
                throw new A2uiCatalogError(
                    $"{source} declares catalog id '{declared}', but the provider was given '{providerId}'.");
            }

            return declared;
        }

        if (providerId is not null)
        {
            return providerId;
        }

        throw new A2uiCatalogError(
            $"{source} declares no 'catalogId' and the provider was given none, so nothing names the catalog.");
    }

    private static A2uiVersion SettleProtocolVersion(
        JsonObject document,
        string? providerVersion,
        string source)
    {
        A2uiVersion? providerPv = null;
        if (providerVersion is not null)
        {
            if (!A2uiVersionExtensions.TryToProtocolVersion(providerVersion, out var parsedProviderPv))
            {
                throw new A2uiCatalogError($"Provider was given invalid protocol version '{providerVersion}'.");
            }

            providerPv = parsedProviderPv;
        }

        if (document.TryGetPropertyValue("protocolVersion", out var declaredNode) && declaredNode is not null)
        {
            if (declaredNode is not JsonValue val || !val.TryGetValue<string>(out var declared) || string.IsNullOrEmpty(declared))
            {
                throw new A2uiCatalogError($"{source} declares a 'protocolVersion' that is not a non-empty string.");
            }

            if (!A2uiVersionExtensions.TryToProtocolVersion(declared, out var docPv))
            {
                throw new A2uiCatalogError($"{source} declares unsupported protocol version '{declared}'.");
            }

            if (providerPv.HasValue && docPv != providerPv.Value)
            {
                throw new A2uiCatalogError(
                    $"{source} declares protocol version '{declared}', but the provider was given '{providerPv.Value.CanonicalValue()}'.");
            }

            return docPv;
        }

        if (providerPv.HasValue)
        {
            return providerPv.Value;
        }

        throw new A2uiCatalogError(
            $"{source} declares no 'protocolVersion' and the provider was given none, so nothing states which protocol it is written against.");
    }
}
