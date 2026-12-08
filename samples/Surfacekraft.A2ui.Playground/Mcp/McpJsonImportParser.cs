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

        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return (definitions, warnings, "JSON input is empty.");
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
            return (definitions, warnings, $"Invalid JSON: {ex.Message}");
        }

        if (root is not JsonObject rootObj)
        {
            return (definitions, warnings, "Expected a JSON object such as { \"mcpServers\": { ... } }.");
        }

        JsonObject? serversObj = null;
        if (rootObj["mcpServers"] is JsonObject mcpServers)
        {
            serversObj = mcpServers;
        }
        else if (rootObj["servers"] is JsonObject vsCodeServers)
        {
            serversObj = vsCodeServers;
        }
        else if (LooksLikeSingleServerObject(rootObj))
        {
            var singleName = ReadString(rootObj, "name") ?? ReadString(rootObj, "id") ?? "imported-server";
            serversObj = new JsonObject { [singleName] = rootObj.DeepClone() };
        }
        else
        {
            serversObj = rootObj;
        }

        var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (rawKey, node) in serversObj)
        {
            if (node is not JsonObject serverObj)
            {
                warnings.Add($"Skipped '{rawKey}': expected a server configuration object.");
                continue;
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
                continue;
            }

            var uniqueId = id;
            var suffix = 2;
            while (!usedIds.Add(uniqueId))
            {
                uniqueId = $"{id}-{suffix++}";
            }

            var url = ReadString(serverObj, "url") ?? ReadString(serverObj, "serverUrl");
            var command = ReadString(serverObj, "command");
            var rawType = (ReadString(serverObj, "transport") ?? ReadString(serverObj, "type"))?.Trim().ToLowerInvariant();

            McpTransportKind transport;
            var httpMode = McpHttpMode.Auto;
            if (!string.IsNullOrWhiteSpace(url) || rawType is "http" or "sse" or "streamablehttp" or "streamable-http" or "streamable_http")
            {
                if (string.IsNullOrWhiteSpace(url))
                {
                    warnings.Add($"Skipped '{rawKey}': HTTP/SSE server is missing 'url'.");
                    continue;
                }

                transport = McpTransportKind.Http;
                httpMode = ParseHttpMode(ReadString(serverObj, "httpMode") ?? rawType);
            }
            else if (!string.IsNullOrWhiteSpace(command))
            {
                transport = McpTransportKind.Stdio;
            }
            else
            {
                warnings.Add($"Skipped '{rawKey}': must specify either 'command' (stdio) or 'url' (http/sse).");
                continue;
            }

            var args = new List<string>();
            if (serverObj["args"] is JsonArray argsArr)
            {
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
            }

            var env = new Dictionary<string, string>(StringComparer.Ordinal);
            var secretEnvKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (serverObj["env"] is JsonObject envObj)
            {
                foreach (var (k, v) in envObj)
                {
                    var val = v is JsonValue jv && jv.TryGetValue<string>(out var s) ? s : v?.ToJsonString() ?? string.Empty;
                    env[k] = val;
                    if (McpSecretHelper.IsSensitiveKey(k))
                    {
                        secretEnvKeys.Add(k);
                    }
                }
            }

            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var secretHeaderKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (serverObj["headers"] is JsonObject headersObj)
            {
                foreach (var (k, v) in headersObj)
                {
                    var val = v is JsonValue jv && jv.TryGetValue<string>(out var s) ? s : v?.ToJsonString() ?? string.Empty;
                    headers[k] = val;
                    if (McpSecretHelper.IsSensitiveKey(k))
                    {
                        secretHeaderKeys.Add(k);
                    }
                }
            }

            var disabledTools = new HashSet<string>(StringComparer.Ordinal);
            if (serverObj["disabledTools"] is JsonArray disabledArr)
            {
                foreach (var item in disabledArr)
                {
                    if (item is JsonValue jv && jv.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s))
                    {
                        disabledTools.Add(s.Trim());
                    }
                }
            }

            var enabled = ReadBool(serverObj, "disabled") is true
                ? false
                : ReadBool(serverObj, "enabled") ?? true;

            var scope = ParseCatalogScope(ReadString(serverObj, "catalogScope"), defaultScope);

            definitions.Add(new McpServerDefinition
            {
                Id = uniqueId,
                Name = displayName,
                Transport = transport,
                HttpMode = httpMode,
                Enabled = enabled,
                CatalogScope = scope,
                Command = command?.Trim(),
                Args = args,
                WorkingDirectory = (ReadString(serverObj, "workingDirectory") ?? ReadString(serverObj, "cwd"))?.Trim(),
                Env = env,
                SecretEnvKeys = secretEnvKeys,
                Url = url?.Trim(),
                Headers = headers,
                SecretHeaderKeys = secretHeaderKeys,
                Instructions = ReadString(serverObj, "instructions")?.Trim(),
                DisabledTools = disabledTools,
            });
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
