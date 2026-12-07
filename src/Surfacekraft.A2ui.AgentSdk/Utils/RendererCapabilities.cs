using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Utils;

/// <summary>
/// Reads and validates client/renderer capability declarations from transport metadata.
/// </summary>
public static class RendererCapabilities
{
    /// <summary>
    /// Extracts and validates renderer capabilities for the given string <paramref name="version"/>.
    /// </summary>
    public static JsonObject? ReadRendererCapabilities(
        JsonNode? metadata,
        string version = A2uiConstants.CanonicalVersion10)
    {
        if (!A2uiVersionExtensions.TryToProtocolVersion(version, out var protocolVersion))
        {
            throw new A2uiCatalogError($"Unsupported protocol version '{version}'.");
        }

        return ReadRendererCapabilities(metadata, protocolVersion);
    }

    /// <summary>
    /// Extracts and validates renderer capabilities for the specified <paramref name="protocolVersion"/>.
    /// </summary>
    public static JsonObject? ReadRendererCapabilities(
        JsonNode? metadata,
        A2uiVersion protocolVersion)
    {
        if (metadata is null)
        {
            return null;
        }

        if (metadata is not JsonObject metadataObj)
        {
            throw new A2uiCatalogError("Transport metadata must be a mapping.");
        }

        var metadataKey = protocolVersion == A2uiVersion.V10
            ? A2uiConstants.A2uiRendererCapabilitiesKey
            : A2uiConstants.A2uiClientCapabilitiesKey;

        if (!metadataObj.TryGetPropertyValue(metadataKey, out var rawNode) || rawNode is null)
        {
            return null;
        }

        if (rawNode is not JsonObject raw)
        {
            throw new A2uiCatalogError($"The '{metadataKey}' metadata value must be a JSON object.");
        }

        var keys = CatalogResolver.GetCapabilitiesKeys(protocolVersion);
        var present = new List<(string Key, JsonNode Node)>();
        foreach (var key in keys)
        {
            if (raw.TryGetPropertyValue(key, out var entryNode) && entryNode is not null)
            {
                present.Add((key, entryNode));
            }
        }

        if (present.Count == 0 && ReferenceEquals(keys, CatalogResolver.V08Keys) && CatalogResolver.IsBareEntry(raw))
        {
            present.Add((keys[0], raw));
        }

        if (present.Count == 0)
        {
            return null;
        }

        var result = new JsonObject();
        foreach (var (key, entryNode) in present)
        {
            result[key] = ValidateEntry(key, entryNode, metadataKey);
        }

        return result;
    }

    private static JsonObject ValidateEntry(string key, JsonNode entryNode, string metadataKey)
    {
        if (entryNode is not JsonObject entry)
        {
            throw new A2uiCatalogError(
                $"The '{key}' capabilities entry under '{metadataKey}' must be a JSON object.");
        }

        try
        {
            if (entry.TryGetPropertyValue("inlineCatalogs", out var inlineNode) && inlineNode is null)
            {
                throw new A2uiCatalogError(
                    $"The 'inlineCatalogs' field in '{key}' renderer capabilities under '{metadataKey}' must be an array of catalog objects.");
            }

            CatalogResolver.ValidateCapabilitiesEntry(
                entry,
                key,
                throwCatalogErrorOnAllErrors: true,
                metadataKey: metadataKey);

            var entryVersion = A2uiVersionExtensions.ToProtocolVersion(key);
            if (entry["inlineCatalogs"] is JsonArray inlineArr)
            {
                foreach (var item in inlineArr)
                {
                    if (item is not JsonObject doc)
                    {
                        throw new A2uiCatalogError(
                            $"Inline catalog entry in '{key}' renderer capabilities under '{metadataKey}' must be a JSON object.");
                    }

                    if (doc.TryGetPropertyValue("protocolVersion", out var rawDocVersionNode))
                    {
                        if (rawDocVersionNode is not JsonValue val || !val.TryGetValue<string>(out var rawDocVersion))
                        {
                            throw new A2uiCatalogError(
                                $"Inline catalog 'protocolVersion' in '{key}' renderer capabilities under '{metadataKey}' must be a string.");
                        }

                        if (!A2uiVersionExtensions.TryToProtocolVersion(rawDocVersion, out var docVersion))
                        {
                            throw new A2uiCatalogError(
                                $"Unsupported inline catalog protocolVersion '{rawDocVersion}' in '{key}' renderer capabilities under '{metadataKey}'.");
                        }

                        if (!CatalogResolver.GetCapabilitiesKeys(docVersion).Contains(key, StringComparer.Ordinal))
                        {
                            throw new A2uiCatalogError(
                                $"Inline catalog protocolVersion '{rawDocVersion}' is incompatible with '{key}' renderer capabilities under '{metadataKey}'.");
                        }
                    }

                    var parsed = A2uiCatalog.FromJson(doc, protocolVersion: entryVersion.CanonicalValue());
                    CatalogResolver.ValidateInlineCatalogLocalRefs(
                        doc,
                        parsed.CatalogId,
                        A2uiVersionExtensions.ToProtocolVersion(parsed.ProtocolVersion));
                }
            }
        }
        catch (A2uiCatalogError)
        {
            throw;
        }
        catch (A2uiError ex)
        {
            throw new A2uiCatalogError(
                $"Invalid '{key}' renderer capabilities under '{metadataKey}': {ex.Message}",
                innerException: ex);
        }

        return (JsonObject)entry.DeepClone();
    }
}
