using System.Text.Json;
using System.Text.Json.Nodes;

namespace Surfacekraft.A2ui.Playground.Mcp;

/// <summary>
/// Parses standard MCP client JSON snippets (<c>{ "mcpServers": { ... } }</c>,
/// VS Code <c>{ "servers": { ... } }</c>, or bare server maps) into <see cref="McpServerDefinition"/> entries.
/// </summary>
public static class McpJsonImportParser
{
    public static (List<McpServerDefinition> Definitions, List<string> Warnings, string? Error) Parse(
        string? rawJson,
        McpCatalogScope defaultScope = McpCatalogScope.All)
    {
        var definitions = new List<McpServerDefinition>();
        var warnings = new List<string>();

        if (!TryParseRootObject(rawJson, out var rootObj, out var parseError))
        {
            return (definitions, warnings, parseError);
        }

        var serversObj = ResolveServersMap(rootObj!);
        var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (rawKey, node) in serversObj)
        {
            if (TryParseServerEntry(rawKey, node, defaultScope, usedIds, warnings, out var definition))
            {
                definitions.Add(definition!);
            }
        }

        if (definitions.Count == 0)
        {
            var err = warnings.Count > 0
                ? string.Join(" ", warnings)
                : "No valid MCP server definitions were found in the JSON snippet.";
            return (definitions, warnings, err);
        }

        return (definitions, warnings, null);
    }

    private static bool TryParseRootObject(string? rawJson, out JsonObject? rootObj, out string? error)
    {
        rootObj = null;
        error = null;

        if (string.IsNullOrWhiteSpace(rawJson))
        {
            error = "JSON input is empty.";
            return false;
        }

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(rawJson, documentOptions: new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            });
        }
        catch (JsonException ex)
        {
            error = $"Invalid JSON: {ex.Message}";
            return false;
        }

        if (root is not JsonObject parsedObj)
        {
            error = "Expected a JSON object such as { \"mcpServers\": { ... } }.";
            return false;
        }

        rootObj = parsedObj;
        return true;
    }

    private static JsonObject ResolveServersMap(JsonObject rootObj)
    {
        if (rootObj["mcpServers"] is JsonObject mcpServers)
        {
            return mcpServers;
        }

        if (rootObj["servers"] is JsonObject vsCodeServers)
        {
            return vsCodeServers;
        }

        if (LooksLikeSingleServerObject(rootObj))
        {
            var singleName = ReadString(rootObj, "name") ?? ReadString(rootObj, "id") ?? "imported-server";
            return new JsonObject { [singleName] = rootObj.DeepClone() };
        }

        return rootObj;
    }

    private static bool TryParseServerEntry(
        string rawKey,
        JsonNode? node,
        McpCatalogScope defaultScope,
        HashSet<string> usedIds,
        List<string> warnings,
        out McpServerDefinition? definition)
    {
        definition = null;
        if (node is not JsonObject serverObj)
        {
            warnings.Add($"Skipped '{rawKey}': expected a server configuration object.");
            return false;
        }

        var displayName = ReadString(serverObj, "name")?.Trim();
        if (string.IsNullOrWhiteSpace(displayName))
        {
            displayName = rawKey.Trim();
        }

        var id = McpSecretHelper.SlugifyId(ReadString(serverObj, "id") ?? rawKey, "mcp-server");
        if (string.Equals(id, "glider", StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add($"Skipped '{rawKey}': server id 'glider' is reserved for the built-in Code Analyzer server.");
            return false;
        }

        var uniqueId = AllocateUniqueId(id, usedIds);
        if (!TryResolveTransport(rawKey, serverObj, warnings, out var transport, out var httpMode, out var command, out var url))
        {
            return false;
        }

        var (env, secretEnvKeys) = ParseKeyValueMapWithSecrets(serverObj["env"] as JsonObject, StringComparer.Ordinal);
        var (headers, secretHeaderKeys) = ParseKeyValueMapWithSecrets(serverObj["headers"] as JsonObject, StringComparer.OrdinalIgnoreCase);

        definition = new McpServerDefinition
        {
            Id = uniqueId,
            Name = displayName,
            Transport = transport,
            HttpMode = httpMode,
            Enabled = ResolveEnabled(serverObj),
            CatalogScope = ParseCatalogScope(ReadString(serverObj, "catalogScope"), defaultScope),
            Command = command?.Trim(),
            Args = ParseArgs(serverObj["args"] as JsonArray),
            WorkingDirectory = (ReadString(serverObj, "workingDirectory") ?? ReadString(serverObj, "cwd"))?.Trim(),
            Env = env,
            SecretEnvKeys = secretEnvKeys,
            Url = url?.Trim(),
            Headers = headers,
            SecretHeaderKeys = secretHeaderKeys,
            Instructions = ReadString(serverObj, "instructions")?.Trim(),
            DisabledTools = ParseDisabledTools(serverObj["disabledTools"] as JsonArray),
        };
        return true;
    }

    private static string AllocateUniqueId(string id, HashSet<string> usedIds)
    {
        var uniqueId = id;
        var suffix = 2;
        while (!usedIds.Add(uniqueId))
        {
            uniqueId = $"{id}-{suffix++}";
        }

        return uniqueId;
    }

    private static bool TryResolveTransport(
        string rawKey,
        JsonObject serverObj,
        List<string> warnings,
        out McpTransportKind transport,
        out McpHttpMode httpMode,
        out string? command,
        out string? url)
    {
        url = ReadString(serverObj, "url") ?? ReadString(serverObj, "serverUrl");
        command = ReadString(serverObj, "command");
        var rawType = (ReadString(serverObj, "transport") ?? ReadString(serverObj, "type"))?.Trim().ToLowerInvariant();
        httpMode = McpHttpMode.Auto;

        if (!string.IsNullOrWhiteSpace(url) || rawType is "http" or "sse" or "streamablehttp" or "streamable-http" or "streamable_http")
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                warnings.Add($"Skipped '{rawKey}': HTTP/SSE server is missing 'url'.");
                transport = default;
                return false;
            }

            transport = McpTransportKind.Http;
            httpMode = ParseHttpMode(ReadString(serverObj, "httpMode") ?? rawType);
            return true;
        }

        if (!string.IsNullOrWhiteSpace(command))
        {
            transport = McpTransportKind.Stdio;
            return true;
        }

        warnings.Add($"Skipped '{rawKey}': must specify either 'command' (stdio) or 'url' (http/sse).");
        transport = default;
        return false;
    }

    private static List<string> ParseArgs(JsonArray? argsArr)
    {
        var args = new List<string>();
        if (argsArr is null)
        {
            return args;
        }

        foreach (var a in argsArr)
        {
            if (a is JsonValue jv && jv.TryGetValue<string>(out var s))
            {
                args.Add(s);
            }
            else if (a is not null)
            {
                args.Add(a.ToJsonString());
            }
        }

        return args;
    }

    private static (Dictionary<string, string> Values, HashSet<string> SecretKeys) ParseKeyValueMapWithSecrets(
        JsonObject? mapObj,
        StringComparer keyComparer)
    {
        var values = new Dictionary<string, string>(keyComparer);
        var secretKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (mapObj is null)
        {
            return (values, secretKeys);
        }

        foreach (var (k, v) in mapObj)
        {
            var val = v is JsonValue jv && jv.TryGetValue<string>(out var s) ? s : v?.ToJsonString() ?? string.Empty;
            values[k] = val;
            if (McpSecretHelper.IsSensitiveKey(k))
            {
                secretKeys.Add(k);
            }
        }

        return (values, secretKeys);
    }

    private static HashSet<string> ParseDisabledTools(JsonArray? disabledArr)
    {
        var disabledTools = new HashSet<string>(StringComparer.Ordinal);
        if (disabledArr is null)
        {
            return disabledTools;
        }

        foreach (var item in disabledArr)
        {
            if (item is JsonValue jv && jv.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s))
            {
                disabledTools.Add(s.Trim());
            }
        }

        return disabledTools;
    }

    private static bool ResolveEnabled(JsonObject serverObj) =>
        ReadBool(serverObj, "disabled") is true
            ? false
            : ReadBool(serverObj, "enabled") ?? true;

    public static McpHttpMode ParseHttpMode(string? raw) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "streamablehttp" or "streamable-http" or "streamable_http" => McpHttpMode.StreamableHttp,
            "sse" => McpHttpMode.Sse,
            _ => McpHttpMode.Auto,
        };

    public static McpCatalogScope ParseCatalogScope(string? raw, McpCatalogScope fallback = McpCatalogScope.All) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "all" => McpCatalogScope.All,
            "playground" or "ui-playground" or "ui_playground" => McpCatalogScope.Playground,
            "code-analyzer" or "codeanalyzer" or "code_analyzer" => McpCatalogScope.CodeAnalyzer,
            _ => fallback,
        };

    private static bool LooksLikeSingleServerObject(JsonObject obj) =>
        obj.ContainsKey("command") || obj.ContainsKey("url") || obj.ContainsKey("serverUrl");

    private static string? ReadString(JsonObject obj, string key) =>
        obj[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static bool? ReadBool(JsonObject obj, string key) =>
        obj[key] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;
}
