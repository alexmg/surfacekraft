using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.CatalogTransformers;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Schema;

namespace Surfacekraft.A2ui.AgentSdk.Tests.Conformance;

internal static partial class ConformanceLoweringHelper
{
    public const string DefaultCatalog = "test_data/catalogs/simplified_catalog_v1_0.json";
    public const string ConformanceSurfaceId = "default_surface";

    public static readonly string[] SuiteVersions = ["v1.0", "v0.9-lowered"];

    private const string OneCatalogPerSurface =
        "v0.9 names one catalog per surface, so the case runs as written in v1.0 only.";

    private const string ReservedPlainKeys =
        "v0.9 reserves the plain path and call keys for data bindings and function calls, so a map literal that uses them runs as written in v1.0 only.";

    private const string NoUserMessage =
        "The v0.9 Action has no userMessage field, so an event carrying one runs as written in v1.0 only.";

    private const string NoSystemFunctions =
        "v0.9 defines no system functions, so a call to @index runs as written in v1.0 only.";

    public static readonly Dictionary<string, string> V1OnlyCases = new(StringComparer.Ordinal)
    {
        ["test_compile_express_index_system_function"] = NoSystemFunctions,
        ["test_compile_express_index_system_function_positional_offset"] = NoSystemFunctions,
        ["test_compile_express_index_system_function_named_offset"] = NoSystemFunctions,
        ["test_decompile_express_index_system_function"] = NoSystemFunctions,
        ["test_express_snippet_lists_system_functions_from_v1_0"] = NoSystemFunctions,
        ["test_compile_express_system_function_with_catalog_id_is_a_validation_error"] = NoSystemFunctions,
        ["test_compile_express_unknown_system_function_is_a_validation_error"] = NoSystemFunctions,
        ["test_compile_express_unreferenced_variable_holding_a_system_function_call_with_catalog_id_is_a_validation_error"] = NoSystemFunctions,
        ["test_compile_express_unreferenced_variable_holding_an_unknown_system_function_is_a_validation_error"] = NoSystemFunctions,
        ["test_compile_express_root_holding_an_unknown_system_function_is_a_validation_error"] = NoSystemFunctions,
        ["test_compile_express_variable_holding_a_system_function_call_is_inlined"] = NoSystemFunctions,
        ["test_compile_express_variable_holding_a_system_function_call_with_catalog_id_is_a_validation_error"] = NoSystemFunctions,
        ["test_decompile_express_system_function_with_catalog_id_is_a_validation_error"] = NoSystemFunctions,
        ["test_decompile_express_unknown_system_function_is_a_validation_error"] = NoSystemFunctions,
        ["test_compile_express_event_user_message"] = NoUserMessage,
        ["test_compile_express_event_user_message_binding_with_context"] = NoUserMessage,
        ["test_decompile_express_event_action_with_user_message"] = NoUserMessage,
        ["test_compile_express_event_user_message_function_call"] = NoUserMessage,
        ["test_decompile_express_event_action_with_function_call_user_message"] = NoUserMessage,
        ["test_express_snippet_teaches_event_user_message_from_v1_0"] = NoUserMessage,
        ["test_compile_express_surface_targeting_names_a_catalog"] = OneCatalogPerSurface,
        ["test_decompile_express_two_surfaces_in_two_catalogs"] = OneCatalogPerSurface,
        ["test_decompile_express_event_action_with_nested_context"] =
            "A v0.9 DynamicValue holds no map, so a map in an event's context runs as written in v1.0 only.",
        ["test_decompile_express_non_identifier_id_before_v1_0_derives_a_variable"] =
            "Already written against a v0.9 catalog to test pre-v1.0 component id derivation, so it runs as written without lowering.",
        ["test_decompile_express_non_identifier_id_from_v1_0_is_a_validation_error"] =
            "Before v1.0, component ids that are not UAX 31 identifiers are derived into variables rather than rejected.",
        ["test_compile_express_non_identifier_id_from_v1_0_is_a_validation_error"] =
            "Before v1.0, component ids need not be UAX 31 identifiers.",
        ["test_compile_express_map_literal_keeps_keys_named_like_express_constructs"] = ReservedPlainKeys,
        ["test_compile_express_map_literal_keeps_quoted_keys_named_like_constructs"] = ReservedPlainKeys,
        ["test_compile_express_map_literals_in_function_arguments_keep_their_keys"] = ReservedPlainKeys,
        ["test_decompile_express_map_with_keys_named_like_express_constructs"] = ReservedPlainKeys,
        ["test_decompile_express_map_with_plain_call_and_args_keys"] = ReservedPlainKeys,
        ["test_decompile_express_map_with_a_binding_key_beside_other_keys"] =
            "Lowered to v0.9, the @path key becomes the plain path key, which v0.9 reserves for data bindings, so the case runs as written in v1.0 only.",
        ["test_compile_express_map_with_call_like_keys_still_rejects_bindings"] =
            "Lowered to v0.9, this SDK does not reject a binding nested in a free-form object property.",
        ["test_compile_express_surface_extensions_variable_reference"] =
            "Surface extensions are only supported in A2UI v1.0 or later.",
        ["test_compile_express_empty_extensions_preserved"] =
            "Surface and component extensions require A2UI v1.0 or later.",
        ["test_decompile_express_component_metadata_writes_extensions"] =
            "Surface and component extensions require A2UI v1.0 or later.",
        ["test_decompile_express_legacy_bare_metadata_on_v1_0"] =
            "Surface and component extensions require A2UI v1.0 or later.",
        ["test_decompile_express_legacy_bare_checks_on_v1_0"] =
            "Tests v1.0 reading the legacy bare checks key, which is the v0.9 key, so it runs as written in v1.0 only.",
        ["test_compile_express_standalone_call_renderer_or_agent_function"] =
            "Protocol v0.9 has no callRendererFunction message.",
        ["test_compile_express_standalone_call_agent_only_function"] =
            "Protocol v0.9 has no callRendererFunction message.",
        ["test_compile_express_standalone_call_renderer_only_function_is_validation_error"] =
            "Protocol v0.9 has no callRendererFunction message.",
        ["test_compile_express_standalone_call_user_activation_function_is_validation_error"] =
            "Protocol v0.9 has no callRendererFunction message.",
        ["test_express_snippet_names_only_agent_callable_functions_for_standalone_calls"] =
            "Protocol v0.9 function schema does not support allowedCallers.",
        ["test_compile_json_newline_in_create_surface_data_model_preserved"] =
            "v0.9 createSurface does not carry inline dataModel.",
        ["test_parse_response_call_renderer_function_renderer_or_agent_succeeds"] =
            "Protocol v0.9 has no callRendererFunction message.",
        ["test_stream_create_surface_inline_components_v10"] =
            "v0.9 createSurface does not carry inline components.",
        ["test_stream_create_surface_inline_components_in_small_chunks_v10"] =
            "v0.9 createSurface does not carry inline components.",
        ["test_stream_multi_catalog_resolution_v10"] = OneCatalogPerSurface,
        ["test_stream_component_catalog_id_arrives_late_v10"] = OneCatalogPerSurface,
        ["test_stream_catalog_id_split_across_chunks_v10"] = OneCatalogPerSurface,
        ["test_stream_second_block_calling_renderer_only_function_fails_v10"] =
            "Protocol v0.9 function schema does not support allowedCallers.",
        ["test_decompile_json_call_renderer_function"] =
            "Protocol v0.9 has no callRendererFunction message.",
        ["test_decompile_json_catalog_qualified_components"] = OneCatalogPerSurface,
    };

    [GeneratedRegex(@"([\u201c""]version[\u201d""]\s*:\s*[\u201c""])(v?1\.0|v0\.9)([\u201d""])")]
    private static partial Regex VersionFieldRegex();

    [GeneratedRegex(@"""@(path|call)""(?=\s*:)")]
    private static partial Regex ReservedKeyFieldRegex();

    [GeneratedRegex(@"""createSurface""\s*:\s*\{")]
    private static partial Regex CreateSurfaceOpenRegex();

    public static string SwapVersion(string version) => version switch
    {
        "1.0" or "v1.0" => "v0.9",
        "v0.9" => "1.0",
        _ => version,
    };

    private static bool IsVersionAtLeast10(string? versionStr)
    {
        if (string.IsNullOrEmpty(versionStr))
        {
            return false;
        }

        var normalized = versionStr.StartsWith('v') ? versionStr[1..] : versionStr;
        return normalized.StartsWith("1.", StringComparison.Ordinal);
    }

    private static JsonNode? ReplaceChildRefs(JsonNode? node)
    {
        switch (node)
        {
            case JsonArray arr:
                return new JsonArray(arr.Select(ReplaceChildRefs).ToArray());
            case JsonObject obj:
                var res = new JsonObject();
                foreach (var kv in obj)
                {
                    if (kv.Key == "$ref" &&
                        kv.Value is JsonValue val &&
                        val.TryGetValue<string>(out var refStr) &&
                        refStr.EndsWith("#/$defs/Child", StringComparison.Ordinal))
                    {
                        res[kv.Key] = refStr[..^"#/$defs/Child".Length] + "#/$defs/ComponentId";
                    }
                    else
                    {
                        res[kv.Key] = ReplaceChildRefs(kv.Value);
                    }
                }

                return res;
            default:
                return node?.DeepClone();
        }
    }

    public static JsonObject LowerCatalogDocument(JsonObject document, string? defaultCatalogId = null)
    {
        var proto = document["protocolVersion"] is JsonValue pv && pv.TryGetValue<string>(out var pStr) ? pStr : null;
        if (proto is not null && !IsVersionAtLeast10(proto))
        {
            var copy = (JsonObject)document.DeepClone();
            if (!string.IsNullOrEmpty(defaultCatalogId) && !copy.ContainsKey("catalogId"))
            {
                copy["catalogId"] = defaultCatalogId;
            }

            return copy;
        }

        var doc = (JsonObject)ReplaceChildRefs(document)!;
        doc["protocolVersion"] = "0.9";
        if (!string.IsNullOrEmpty(defaultCatalogId) && !doc.ContainsKey("catalogId"))
        {
            doc["catalogId"] = defaultCatalogId;
        }

        if (doc["functions"] is JsonObject functions)
        {
            var loweredFunctions = new JsonObject();
            foreach (var kv in functions)
            {
                if (kv.Value is JsonObject fnVal)
                {
                    var fnCopy = (JsonObject)fnVal.DeepClone();
                    fnCopy.Remove("allowedCallers");
                    fnCopy.Remove("requiresUserActivation");
                    if (fnCopy["returnType"] is JsonValue rtv && rtv.TryGetValue<string>(out var rts) && rts == "validationResult")
                    {
                        fnCopy["returnType"] = "boolean";
                    }

                    if (fnCopy["properties"] is JsonObject props)
                    {
                        if (props.ContainsKey("@call"))
                        {
                            var callNode = props["@call"]?.DeepClone();
                            props.Remove("@call");
                            props["call"] = callNode;
                        }

                        if (props["returnType"] is JsonObject retProp &&
                            retProp["const"] is JsonValue rcv &&
                            rcv.TryGetValue<string>(out var rcs) &&
                            rcs == "validationResult")
                        {
                            props["returnType"] = new JsonObject { ["const"] = "boolean" };
                        }
                    }

                    if (fnCopy["required"] is JsonArray req)
                    {
                        var newReq = new JsonArray();
                        foreach (var item in req)
                        {
                            var s = item?.GetValue<string>();
                            newReq.Add(s == "@call" ? "call" : item?.DeepClone());
                        }

                        fnCopy["required"] = newReq;
                    }

                    loweredFunctions[kv.Key] = fnCopy;
                }
                else
                {
                    loweredFunctions[kv.Key] = kv.Value?.DeepClone();
                }
            }

            doc["functions"] = loweredFunctions;
        }

        if (doc["$defs"]?["anyFunction"]?["discriminator"] is JsonObject disc &&
            disc["propertyName"] is JsonValue dpn &&
            dpn.TryGetValue<string>(out var dpStr) &&
            dpStr == "@call")
        {
            disc["propertyName"] = "call";
        }

        return doc;
    }

    private static (JsonObject? Doc, string? DefaultId) RawCatalogDoc(JsonNode? entry)
    {
        var inner = entry is JsonObject wrapper && wrapper.ContainsKey("catalog")
            ? wrapper["catalog"]
            : entry;

        if (inner is JsonValue val && val.TryGetValue<string>(out var relPath))
        {
            var doc = ConformanceTestHelper.LoadJsonFile(relPath);
            var fileName = Path.GetFileName(relPath);
            var defaultId = fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                ? fileName[..^5]
                : fileName;
            return (doc, defaultId);
        }

        if (inner is JsonObject obj)
        {
            return (obj, "inline");
        }

        return (null, null);
    }

    public static string? CaseCatalogVersion(JsonObject? args)
    {
        if (args is null)
        {
            return null;
        }

        var entry = args["catalog"];
        if (entry is null && args["catalogs"] is JsonArray catalogs && catalogs.Count > 0)
        {
            entry = catalogs[0];
        }

        if (entry is null)
        {
            return null;
        }

        var (doc, _) = RawCatalogDoc(entry);
        return doc?["protocolVersion"] is JsonValue pv && pv.TryGetValue<string>(out var ps) ? ps : null;
    }

    public static bool CaseDeclaresV1(JsonObject? args)
    {
        if (args is null)
        {
            return true;
        }

        var entries = new List<JsonNode>();
        if (args["catalog"] is { } c)
        {
            entries.Add(c);
        }

        if (args["catalogs"] is JsonArray arr)
        {
            foreach (var item in arr)
            {
                if (item is not null)
                {
                    entries.Add(item);
                }
            }
        }

        if (entries.Count == 0)
        {
            return true;
        }

        foreach (var entry in entries)
        {
            var (doc, _) = RawCatalogDoc(entry);
            var proto = doc?["protocolVersion"] is JsonValue pv && pv.TryGetValue<string>(out var ps) ? ps : null;
            if (proto is null || IsVersionAtLeast10(proto))
            {
                return true;
            }
        }

        return false;
    }

    public static string? FirstCatalogId(JsonObject? args, string defaultCatalog = DefaultCatalog)
    {
        JsonNode? entry = args?["catalog"];
        if (entry is null && args?["catalogs"] is JsonArray catalogs && catalogs.Count > 0)
        {
            entry = catalogs[0];
        }

        entry ??= JsonValue.Create(defaultCatalog);
        var (doc, defaultId) = RawCatalogDoc(entry);
        var catId = doc?["catalogId"] is JsonValue cv && cv.TryGetValue<string>(out var cs) ? cs : null;
        return !string.IsNullOrEmpty(catId) ? catId : defaultId;
    }

    public static string? InjectedCatalogId(JsonObject testCase, string defaultCatalog = DefaultCatalog)
    {
        if (testCase.ToJsonString().Contains("catalogId", StringComparison.Ordinal))
        {
            return null;
        }

        return testCase["args"] is JsonObject args ? FirstCatalogId(args, defaultCatalog) : null;
    }

    public static JsonNode? LowerCatalogEntry(JsonNode? entry)
    {
        if (entry is JsonObject wrapper && wrapper.ContainsKey("catalog"))
        {
            var res = (JsonObject)wrapper.DeepClone();
            res["catalog"] = LowerCatalogEntry(wrapper["catalog"]);
            return res;
        }

        if (entry is JsonValue val && val.TryGetValue<string>(out var relPath))
        {
            var doc = ConformanceTestHelper.LoadJsonFile(relPath);
            var fileName = Path.GetFileName(relPath);
            var defaultId = fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                ? fileName[..^5]
                : fileName;
            return LowerCatalogDocument(doc, defaultId);
        }

        if (entry is JsonObject obj)
        {
            return LowerCatalogDocument(obj, "inline");
        }

        return entry?.DeepClone();
    }

    public static string LowerText(string text, string? catalogId = null)
    {
        var lowered = VersionFieldRegex().Replace(text, m => $"{m.Groups[1].Value}{SwapVersion(m.Groups[2].Value)}{m.Groups[3].Value}");
        lowered = ReservedKeyFieldRegex().Replace(lowered, "\"$1\"");
        if (catalogId is not null)
        {
            var catJson = JsonSerializer.Serialize(catalogId);
            lowered = CreateSurfaceOpenRegex().Replace(lowered, $"\"createSurface\": {{\"catalogId\": {catJson}, ");
        }

        return lowered;
    }

    private static JsonNode? RenameKeysIn(JsonNode? node, bool lower)
    {
        switch (node)
        {
            case JsonArray arr:
                return new JsonArray(arr.Select(item => RenameKeysIn(item, lower)).ToArray());
            case JsonObject obj:
                var isTemplate = obj.ContainsKey("componentId");
                var isComponent = obj.ContainsKey("id") && obj.ContainsKey("component");
                var res = new JsonObject();
                foreach (var kv in obj)
                {
                    var mappedKey = kv.Key;
                    if (!isTemplate)
                    {
                        mappedKey = kv.Key switch
                        {
                            "@path" when lower => "path",
                            "@call" when lower => "call",
                            "path" when !lower => "@path",
                            "call" when !lower => "@call",
                            "@checks" when lower && isComponent => "checks",
                            "@accessibility" when lower && isComponent => "accessibility",
                            "checks" when !lower && isComponent => "@checks",
                            "accessibility" when !lower && isComponent => "@accessibility",
                            _ => kv.Key,
                        };
                    }

                    res[mappedKey] = RenameKeysIn(kv.Value, lower);
                }

                return res;
            default:
                return node?.DeepClone();
        }
    }

    public static JsonNode? LiftValueKeys(JsonNode? node) => RenameKeysIn(node, lower: false);

    private static JsonObject RenameReservedKeys(JsonObject message, bool lower)
    {
        var result = new JsonObject();
        foreach (var kv in message)
        {
            if (kv.Value is JsonObject bodySrc)
            {
                var body = new JsonObject();
                foreach (var bkv in bodySrc)
                {
                    if (bkv.Key is "components" or "callFunction")
                    {
                        body[bkv.Key] = RenameKeysIn(bkv.Value, lower);
                    }
                    else
                    {
                        body[bkv.Key] = bkv.Value?.DeepClone();
                    }
                }

                result[kv.Key] = body;
            }
            else
            {
                result[kv.Key] = kv.Value?.DeepClone();
            }
        }

        return result;
    }

    public static JsonArray LowerMessages(JsonArray messages, string? defaultCatalogId = null)
    {
        var lowered = new JsonArray();
        foreach (var msgNode in messages)
        {
            if (msgNode is not JsonObject rawMsg)
            {
                lowered.Add(msgNode?.DeepClone());
                continue;
            }

            var msg = RenameReservedKeys(rawMsg, lower: true);
            var verStr = msg["version"] is JsonValue vv && vv.TryGetValue<string>(out var vs) ? SwapVersion(vs) : "v0.9";
            msg["version"] = verStr;

            if (msg["createSurface"] is JsonObject create)
            {
                var createCopy = (JsonObject)create.DeepClone();
                var components = createCopy["components"]?.DeepClone();
                createCopy.Remove("components");
                var dataModel = createCopy["dataModel"]?.DeepClone();
                createCopy.Remove("dataModel");
                if (defaultCatalogId is not null && !createCopy.ContainsKey("catalogId"))
                {
                    createCopy["catalogId"] = defaultCatalogId;
                }

                var surfaceId = createCopy["surfaceId"]?.DeepClone();
                lowered.Add(new JsonObject
                {
                    ["version"] = verStr,
                    ["createSurface"] = createCopy,
                });

                if (components is not null)
                {
                    lowered.Add(new JsonObject
                    {
                        ["version"] = verStr,
                        ["updateComponents"] = new JsonObject
                        {
                            ["surfaceId"] = surfaceId?.DeepClone(),
                            ["components"] = components,
                        },
                    });
                }

                if (dataModel is not null)
                {
                    lowered.Add(new JsonObject
                    {
                        ["version"] = verStr,
                        ["updateDataModel"] = new JsonObject
                        {
                            ["surfaceId"] = surfaceId?.DeepClone(),
                            ["path"] = "/",
                            ["value"] = dataModel,
                        },
                    });
                }
            }
            else
            {
                lowered.Add(msg);
            }
        }

        return lowered;
    }

    public static JsonArray LiftMessages(
        IEnumerable<JsonObject> messages,
        bool join = false,
        string? injectedCatalogId = null)
    {
        var lifted = new JsonArray();
        foreach (var rawMsg in messages)
        {
            var msg = RenameReservedKeys(rawMsg, lower: false);
            var lastCreate = lifted.Count > 0 && lifted[^1] is JsonObject lastObj && lastObj["createSurface"] is JsonObject lc
                ? lc
                : null;
            var lastSurfaceId = lastCreate?["surfaceId"] is JsonValue lsv && lsv.TryGetValue<string>(out var lss) ? lss : null;

            if (join &&
                lastCreate is not null &&
                msg["updateComponents"] is JsonObject updComp &&
                updComp["surfaceId"]?.GetValue<string>() == lastSurfaceId &&
                !lastCreate.ContainsKey("components"))
            {
                lastCreate["components"] = updComp["components"]?.DeepClone();
                continue;
            }

            if (join &&
                lastCreate is not null &&
                msg["updateDataModel"] is JsonObject updDm &&
                updDm["surfaceId"]?.GetValue<string>() == lastSurfaceId &&
                updDm["path"]?.GetValue<string>() == "/" &&
                !lastCreate.ContainsKey("dataModel"))
            {
                lastCreate["dataModel"] = updDm["value"]?.DeepClone();
                continue;
            }

            var verStr = msg["version"] is JsonValue vv && vv.TryGetValue<string>(out var vs) ? SwapVersion(vs) : "1.0";
            if (msg["createSurface"] is JsonObject cs)
            {
                var create = new JsonObject();
                foreach (var kv in cs)
                {
                    if (kv.Key == "sendDataModel" && kv.Value is JsonValue sdm && sdm.TryGetValue<bool>(out var sb) && !sb)
                    {
                        continue;
                    }

                    if (injectedCatalogId is not null &&
                        kv.Key == "catalogId" &&
                        kv.Value is JsonValue cv &&
                        cv.TryGetValue<string>(out var csId) &&
                        csId == injectedCatalogId)
                    {
                        continue;
                    }

                    create[kv.Key] = kv.Value?.DeepClone();
                }

                lifted.Add(new JsonObject
                {
                    ["version"] = verStr,
                    ["createSurface"] = create,
                });
            }
            else
            {
                var liftedMsg = (JsonObject)msg.DeepClone();
                liftedMsg["version"] = verStr;
                lifted.Add(liftedMsg);
            }
        }

        return lifted;
    }

    public static JsonArray LiftParts(
        JsonArray parts,
        bool join = false,
        string? injectedCatalogId = null)
    {
        var lifted = new JsonArray();
        foreach (var partNode in parts)
        {
            if (partNode is JsonObject partObj && partObj["a2ui"] is JsonArray a2uiArr)
            {
                lifted.Add(new JsonObject
                {
                    ["a2ui"] = LiftMessages(a2uiArr.OfType<JsonObject>(), join, injectedCatalogId),
                });
            }
            else
            {
                lifted.Add(partNode?.DeepClone());
            }
        }

        return lifted;
    }

    public static JsonObject LowerCapabilities(JsonObject capabilities)
    {
        var result = new JsonObject();
        foreach (var kv in capabilities)
        {
            result[SwapVersion(kv.Key)] = kv.Value?.DeepClone();
        }

        return result;
    }

    public static string? V09SkipReason(string suite, JsonObject testCase)
    {
        var name = ConformanceTestHelper.AsString(testCase["name"]) ?? string.Empty;
        if (V1OnlyCases.TryGetValue(name, out var reason))
        {
            return reason;
        }

        if (suite == "agent/multi_catalog_formats.yaml")
        {
            return OneCatalogPerSurface;
        }

        var args = testCase["args"] as JsonObject;
        var catalogSource = args ?? testCase;
        var catVer = CaseCatalogVersion(catalogSource);
        if (catVer is "0.8" or "v0.8" or "0.9" or "v0.9")
        {
            return $"Case already targets protocol version {catVer}.";
        }

        var catalogs = catalogSource["catalogs"] as JsonArray;
        var formats = new List<string>();
        if (args is not null)
        {
            var fmt = ConformanceTestHelper.AsString(args["format"]);
            if (!string.IsNullOrEmpty(fmt))
            {
                formats.Add(fmt);
            }
            else if (ConformanceTestHelper.AsString(testCase["action"]) == "create_processor")
            {
                formats.Add("express");
            }

            var fmtOverride = ConformanceTestHelper.AsString(args["format_override"]);
            if (!string.IsNullOrEmpty(fmtOverride))
            {
                formats.Add(fmtOverride);
            }
        }

        if (testCase["turns"] is JsonArray turns)
        {
            foreach (var turn in turns.OfType<JsonObject>())
            {
                if (turn.ContainsKey("response"))
                {
                    var turnFmt = ConformanceTestHelper.AsString(turn["format"]) ?? "direct_json";
                    formats.Add(turnFmt);
                }
            }
        }

        foreach (var fmtName in formats)
        {
            if (fmtName is "elemental" or "atom")
            {
                return $"Experimental format {fmtName} does not target lowered v0.9 suites.";
            }
        }

        if (catalogs is { Count: > 1 } && formats.Contains("express", StringComparer.Ordinal))
        {
            return OneCatalogPerSurface;
        }

        if (args is not null &&
            ConformanceTestHelper.AsString(args["format"]) == "direct_json" &&
            ConformanceTestHelper.AsString(testCase["action"]) == "generate_prompt_snippet")
        {
            return "The Direct JSON snippet embeds the schemas of the catalogs' version, so the case runs as written in v1.0 only.";
        }

        if (testCase.ToJsonString().Contains("callRendererFunction", StringComparison.Ordinal))
        {
            return "Protocol v0.9 has no callRendererFunction message.";
        }

        return null;
    }

    public static JsonObject LowerCase(JsonObject testCase, string defaultCatalog = DefaultCatalog)
    {
        var lowered = (JsonObject)testCase.DeepClone();
        var args = lowered["args"] as JsonObject ?? new JsonObject();
        var fmt = ConformanceTestHelper.AsString(args["format"]);
        var action = ConformanceTestHelper.AsString(lowered["action"]);

        var injId = fmt == "direct_json" ? InjectedCatalogId(testCase, defaultCatalog) : null;
        var defaultCatId = FirstCatalogId(args, defaultCatalog);

        if (args.ContainsKey("catalog"))
        {
            args["catalog"] = LowerCatalogEntry(args["catalog"]);
        }
        else if (args["catalogs"] is JsonArray cats)
        {
            args["catalogs"] = new JsonArray(cats.Select(LowerCatalogEntry).ToArray());
        }
        else
        {
            args["catalog"] = LowerCatalogEntry(JsonValue.Create(defaultCatalog));
        }

        if (args["renderer_capabilities"] is JsonObject caps)
        {
            args["renderer_capabilities"] = LowerCapabilities(caps);
        }

        lowered["args"] = args;

        if (fmt == "direct_json")
        {
            if (action is "compile" or "parse_response" && lowered["input"] is JsonValue iv && iv.TryGetValue<string>(out var inputStr))
            {
                lowered["input"] = LowerText(inputStr, injId);
            }
            else if (action == "parse_chunk" && lowered["steps"] is JsonArray steps)
            {
                foreach (var step in steps.OfType<JsonObject>())
                {
                    if (step["input"] is JsonValue siv && siv.TryGetValue<string>(out var stepInput))
                    {
                        step["input"] = LowerText(stepInput, injId);
                    }
                }
            }
        }

        if (action == "decompile" && lowered["messages"] is JsonArray msgs)
        {
            lowered["messages"] = LowerMessages(msgs, defaultCatId);
        }

        return lowered;
    }

    public static CatalogConfig CatalogConfigFromDocument(JsonNode? refNode)
    {
        var transformers = new List<CatalogTransformer>();
        if (refNode is JsonObject wrapper && wrapper.ContainsKey("catalog"))
        {
            if (wrapper["transformers"] is JsonArray trArr)
            {
                foreach (var item in trArr.OfType<JsonObject>())
                {
                    if (item.TryGetPropertyValue("component_pruning", out var compNode) && compNode is JsonArray compArr)
                    {
                        transformers.Add(new ComponentPruningTransformer(compArr.Select(n => n!.GetValue<string>())));
                    }
                    else if (item.TryGetPropertyValue("function_pruning", out var fnNode) && fnNode is JsonArray fnArr)
                    {
                        transformers.Add(new FunctionPruningTransformer(fnArr.Select(n => n!.GetValue<string>())));
                    }
                    else
                    {
                        throw new ArgumentException($"Unknown transformer: {item.ToJsonString()}");
                    }
                }
            }

            refNode = wrapper["catalog"];
        }

        if (refNode is JsonObject docObj)
        {
            var proto = docObj.ContainsKey("protocolVersion") ? null : "1.0";
            var catId = docObj.ContainsKey("catalogId") ? null : "inline";
            var cat = new InMemoryCatalogProvider(docObj, proto, catId).Load();
            return new CatalogConfig(cat, transformers);
        }

        var relPath = ConformanceTestHelper.AsString(refNode)
            ?? throw new InvalidOperationException("Catalog entry must be a string path or object.");
        var fullPath = ConformanceTestHelper.ResolveConformancePath(relPath);
        var fileDoc = JsonNode.Parse(File.ReadAllText(fullPath))!.AsObject();
        var fileProto = fileDoc.ContainsKey("protocolVersion") ? null : "1.0";
        var fileName = Path.GetFileName(relPath);
        var fallbackId = fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            ? fileName[..^5]
            : fileName;
        var fileCatId = fileDoc.ContainsKey("catalogId") ? null : fallbackId;
        var loadedCat = new FileSystemCatalogProvider(fullPath, fileProto, fileCatId).Load();
        return new CatalogConfig(loadedCat, transformers);
    }

    public static A2uiCatalog SetupCatalogFromDocument(JsonNode? refNode) =>
        CatalogConfigFromDocument(refNode).TransformedCatalog;

    public static List<A2uiCatalog> CatalogsFor(JsonObject args)
    {
        if (args["catalogs"] is JsonArray catsArr)
        {
            return catsArr.Select(SetupCatalogFromDocument).ToList();
        }

        return [SetupCatalogFromDocument(args["catalog"] ?? JsonValue.Create(DefaultCatalog))];
    }

    public static List<IReadOnlyList<JsonObject>>? LoadExamples(JsonArray? examplesArr, bool lower = false, string? defaultCatalogId = null)
    {
        if (examplesArr is null || examplesArr.Count == 0)
        {
            return null;
        }

        var result = new List<IReadOnlyList<JsonObject>>();
        foreach (var exNode in examplesArr)
        {
            var relPath = ConformanceTestHelper.AsString(exNode)!;
            var fullPath = ConformanceTestHelper.ResolveConformancePath(relPath);
            var parsed = JsonNode.Parse(File.ReadAllText(fullPath));
            var arr = parsed switch
            {
                JsonArray a => a,
                JsonObject o when o["messages"] is JsonArray m => m,
                JsonObject o => [o],
                _ => throw new InvalidOperationException($"Unexpected example JSON in {relPath}"),
            };

            if (lower)
            {
                arr = LowerMessages(arr, defaultCatalogId);
            }

            result.Add(MessageHelpers.ToMessageModels(arr.OfType<JsonObject>()));
        }

        return result;
    }

    public static string? ResolveProtocolVersion(JsonObject testCase)
    {
        if (testCase["protocolVersion"] is JsonValue pv && pv.TryGetValue<string>(out var pStr))
        {
            return pStr;
        }

        if (testCase["catalog"] is JsonObject cat && cat["protocolVersion"] is JsonValue cpv && cpv.TryGetValue<string>(out var cpStr))
        {
            return cpStr;
        }

        if (testCase["catalogs"] is JsonArray cats && cats.Count > 0 && cats[0] is JsonObject fc && fc["protocolVersion"] is JsonValue fpv && fpv.TryGetValue<string>(out var fpStr))
        {
            return fpStr;
        }

        return null;
    }

    public static void AssertErrorMatches(JsonNode? expectErrorNode, Action action, string contextLabel)
    {
        var ex = Assert.ThrowsAny<Exception>(action);
        AssertExceptionMatches(expectErrorNode, ex, contextLabel);
    }

    public static void AssertExceptionMatches(JsonNode? expectErrorNode, Exception ex, string contextLabel)
    {
        if (expectErrorNode is JsonObject errObj)
        {
            var category = ConformanceTestHelper.AsString(errObj["category"]);
            if (!string.IsNullOrEmpty(category))
            {
                switch (category)
                {
                    case "ParseError":
                        Assert.IsAssignableFrom<A2uiParseError>(ex);
                        break;
                    case "ValidationError":
                        Assert.IsAssignableFrom<A2uiValidationError>(ex);
                        break;
                    case "CatalogError":
                        Assert.IsAssignableFrom<A2uiCatalogError>(ex);
                        break;
                    case "IntegrityError":
                        Assert.IsAssignableFrom<A2uiIntegrityError>(ex);
                        break;
                    case "RecursionError":
                        Assert.IsAssignableFrom<A2uiRecursionError>(ex);
                        break;
                    case "CompilationError":
                        Assert.True(
                            ex is A2uiCompilationError || ex is IA2uiCompilationError,
                            $"{contextLabel}: Expected compilation error, got {ex.GetType().Name}: {ex.Message}");
                        break;
                }
            }

            var message = ConformanceTestHelper.AsString(errObj["message"]);
            if (!string.IsNullOrEmpty(message))
            {
                AssertMessageMatches(message, ex.Message, contextLabel);
            }

            if (errObj["details"] is JsonArray expectedDetails)
            {
                var actualDetails = ex is A2uiError a2uiEx ? a2uiEx.Details : [];
                foreach (var d in expectedDetails.OfType<JsonObject>())
                {
                    var expPath = ConformanceTestHelper.AsString(d["path"]);
                    var expCode = ConformanceTestHelper.AsString(d["code"]);
                    Assert.True(
                        actualDetails.Any(a => a.Path == expPath && a.Code == expCode),
                        $"{contextLabel}: Expected error detail ({expPath}, {expCode}), got [{string.Join(", ", actualDetails.Select(a => $"({a.Path}, {a.Code})"))}]");
                }
            }
        }
        else if (expectErrorNode is not null)
        {
            var message = ConformanceTestHelper.AsString(expectErrorNode);
            if (!string.IsNullOrEmpty(message))
            {
                AssertMessageMatches(message, ex.Message, contextLabel);
            }
        }
    }

    public static void AssertMessageMatches(string expectedPatternOrText, string actualMessage, string contextLabel)
    {
        var pattern = AlignErrorMatch(expectedPatternOrText);
        if (Regex.IsMatch(actualMessage, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline))
        {
            return;
        }

        Assert.Fail($"{contextLabel}: Expected error matching '{expectedPatternOrText}' (aligned: '{pattern}'), got '{actualMessage}'");
    }

    private static string AlignErrorMatch(string expectError)
    {
        if (string.IsNullOrEmpty(expectError))
        {
            return expectError;
        }

        if (expectError.Contains("required property", StringComparison.Ordinal))
        {
            return $"({expectError}|Field required)";
        }

        if (expectError.Contains("'v0.9' was expected", StringComparison.Ordinal))
        {
            return $"({expectError}|Input should be 'v0.9')";
        }

        if (expectError.Contains("is not of type", StringComparison.Ordinal))
        {
            return $"({expectError}|Input should be a valid)";
        }

        if (expectError.Contains("Validation failed", StringComparison.Ordinal))
        {
            return $"({expectError}|Field required|Extra inputs are not permitted)";
        }

        return expectError;
    }

    public static JsonArray PartsToJsonArray(IEnumerable<StreamPart> parts)
    {
        var arr = new JsonArray();
        foreach (var part in parts)
        {
            arr.Add(PartToJsonObject(part));
        }

        return arr;
    }

    public static JsonObject PartToJsonObject(StreamPart part)
    {
        return part switch
        {
            TextPart tp => new JsonObject { ["text"] = tp.Text },
            A2uiPart ap => new JsonObject { ["a2ui"] = new JsonArray(ap.A2ui.Select(m => m.DeepClone()).ToArray()) },
            ErrorPart ep => new JsonObject
            {
                ["error"] = new JsonObject
                {
                    ["category"] = CategoryOf(ep.Error),
                },
            },
            _ => throw new InvalidOperationException($"Unexpected part type: {part.GetType().Name}"),
        };
    }

    public static string CategoryOf(Exception error) => error switch
    {
        A2uiParseError => "ParseError",
        A2uiRecursionError => "RecursionError",
        A2uiIntegrityError => "IntegrityError",
        A2uiValidationError => "ValidationError",
        A2uiCatalogError => "CatalogError",
        A2uiCompilationError or IA2uiCompilationError => "CompilationError",
        _ => error.GetType().Name,
    };

    public static JsonArray MergeTextParts(JsonArray parts)
    {
        var merged = new JsonArray();
        foreach (var node in parts)
        {
            if (node is JsonObject obj &&
                obj.ContainsKey("text") &&
                merged.Count > 0 &&
                merged[^1] is JsonObject prevObj &&
                prevObj.ContainsKey("text"))
            {
                var combinedText = (prevObj["text"]?.GetValue<string>() ?? "") + (obj["text"]?.GetValue<string>() ?? "");
                merged[^1] = new JsonObject { ["text"] = combinedText };
            }
            else
            {
                merged.Add(node?.DeepClone());
            }
        }

        return merged;
    }
}
