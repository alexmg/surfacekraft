using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Shared;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Compiles A2UI Express DSL source text into canonical A2UI JSON message dictionaries.
/// </summary>
public sealed partial class ExpressCompiler
{
    private const string SurfaceStatement = "surface";
    private const string CreateSurfaceStatement = "createSurface";
    private const string DeleteSurfaceStatement = "deleteSurface";
    private const string SendDataModelKey = "sendDataModel";
    private const string UpdateKey = "update";
    private const string FunctionCallIdKey = "functionCallId";
    private const string IdKey = "id";
    private const string ExtensionsKey = "extensions";

    private static readonly HashSet<string> SurfaceHeaderAllowedKeywords =
        ["surfaceId", "catalogId", SendDataModelKey, UpdateKey, ExtensionsKey];
    private static readonly HashSet<string> EventKeywords = ["userMessage", "context"];
    private static readonly HashSet<string> ReservedVariableNames =
        [SurfaceStatement, CreateSurfaceStatement, DeleteSurfaceStatement, "Event", "_template"];

    [GeneratedRegex(@"<a2ui(?:\s[^>]*)?>", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex OpenSentinelRegex();

    [GeneratedRegex(@"</a2ui\s*>", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex CloseSentinelRegex();

    [GeneratedRegex(
        @"[rR]""""""[\s\S]*?(?:""""""|\z)|[rR]""[^\r\n""]*(?:""|\z)|""""""(?:\\[\s\S]|[^\\])*?(?:""""""|\z)|""(?:\\[\s\S]|[^\\""\r\n])*(?:""|\z)|(?:#|//|--)[^\r\n]*|/\*[\s\S]*?(?:\*/|\z)",
        RegexOptions.Compiled)]
    private static partial Regex SentinelTokenRegex();

    [GeneratedRegex(
        @"([rR]""""""[\s\S]*?""""""|[rR]""[^\r\n""]*""|""""""(?:\\[\s\S]|[^\\])*?""""""|""(?:\\[\s\S]|[^\\""])*""|(?:#|//)[^\r\n]*|/\*[\s\S]*?\*/)|--([^\r\n]*)",
        RegexOptions.Compiled)]
    private static partial Regex SqlCommentOrTokenRegex();

    [GeneratedRegex(@"^[ \t]*([a-zA-Z_][a-zA-Z0-9_]*)[ \t]*=(?!=)", RegexOptions.Multiline | RegexOptions.Compiled)]
    private static partial Regex DeclaredLhsRegex();

    [GeneratedRegex(@"^([ \t]*[a-zA-Z_][a-zA-Z0-9_]*)[ \t]*(\r?\n)[ \t]*([a-zA-Z0-9_]+)(?=[ \t]*=(?!=))", RegexOptions.Multiline | RegexOptions.Compiled)]
    private static partial Regex SplitLhsRegex();

    [GeneratedRegex(@"(\$[a-zA-Z0-9_/]*/)[ \t]*(\r?\n)[ \t]*([a-zA-Z0-9_/]+)", RegexOptions.Compiled)]
    private static partial Regex SplitDataPathRegex();

    [GeneratedRegex(@"^[a-zA-Z_][a-zA-Z0-9_]*$", RegexOptions.Compiled)]
    private static partial Regex IdentOnlyRegex();

    [GeneratedRegex(@"^[ \t]*=(?!=)", RegexOptions.Compiled)]
    private static partial Regex AssignEqualsRegex();

    [GeneratedRegex(@"([(\[,:=][ \t]*\r?\n?[ \t]*|[(\[,:=][ \t]*)([a-zA-Z_][a-zA-Z0-9_]*)[ \t]*(\r?\n)[ \t]*([a-zA-Z0-9_]+)(?=[ \t]*[,)\]}]|\s*\r?\n)", RegexOptions.Compiled)]
    private static partial Regex SplitArgIdentRegex();

    [GeneratedRegex(@"^(?:0|[1-9][0-9]*)$", RegexOptions.Compiled)]
    private static partial Regex ArrayIndexRegex();

    private const int MaxArrayIndex = 10_000;

    private readonly IReadOnlyList<A2uiCatalog> _catalogs;
    private readonly Dictionary<string, CatalogSchemaHelper> _systemFunctionHelpers = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets the validated catalogs configured for this compiler.
    /// </summary>
    public IReadOnlyList<A2uiCatalog> Catalogs => _catalogs;

    /// <summary>
    /// Gets the target wire-format protocol version string.
    /// </summary>
    public string Version { get; }

    /// <summary>
    /// Gets the catalog schema helpers keyed by catalog identifier.
    /// </summary>
    public Dictionary<string, CatalogSchemaHelper> Helpers { get; }

    /// <summary>
    /// Initializes a new <see cref="ExpressCompiler"/> for the specified catalogs and optional protocol version.
    /// </summary>
    /// <param name="catalogs">The catalogs whose components and functions can be compiled.</param>
    /// <param name="version">Optional protocol version override; defaults to the version shared by <paramref name="catalogs"/>.</param>
    public ExpressCompiler(IEnumerable<A2uiCatalog> catalogs, string? version = null)
    {
        var (checkedCatalogs, resolvedVersion, helpers) = CatalogHelpers.BuildCatalogHelpers(catalogs, version);
        _catalogs = checkedCatalogs;
        Version = resolvedVersion;
        Helpers = helpers;
    }

    /// <summary>
    /// Starts an incremental compilation session for streaming Express DSL chunks.
    /// </summary>
    /// <param name="defaultSurfaceId">Default surface identifier used when statements omit an explicit <c>surface(...)</c> directive.</param>
    /// <param name="version">Optional protocol version override for the session.</param>
    /// <returns>A new <see cref="ExpressStreamSession"/>.</returns>
    public ExpressStreamSession StartStream(string defaultSurfaceId = "default", string? version = null) =>
        new(this, defaultSurfaceId, version);

    internal static string StripSentinelTags(string source)
    {
        var segments = new List<(bool IsTok, string Text)>();
        int pos = 0;
        foreach (Match m in SentinelTokenRegex().Matches(source))
        {
            if (m.Index > pos)
                segments.Add((false, source[pos..m.Index]));
            var tok = m.Value;
            if (!tok.StartsWith('"') && !tok.StartsWith('r') && !tok.StartsWith('R') && !tok.StartsWith("/*", StringComparison.Ordinal))
            {
                var closeM = CloseSentinelRegex().Match(tok);
                if (closeM.Success)
                {
                    if (closeM.Index > 0)
                        segments.Add((true, tok[..closeM.Index]));
                    segments.Add((false, tok[closeM.Index..]));
                    pos = m.Index + m.Length;
                    continue;
                }
            }
            segments.Add((true, tok));
            pos = m.Index + m.Length;
        }
        if (pos < source.Length)
            segments.Add((false, source[pos..]));

        bool hasOpen = segments.Any(s => !s.IsTok && OpenSentinelRegex().IsMatch(s.Text));
        var sb = new StringBuilder();
        bool inside = !hasOpen;
        foreach (var (isTok, seg) in segments)
        {
            if (isTok)
            {
                if (inside)
                    sb.Append(seg);
                continue;
            }

            int cursor = 0;
            while (cursor < seg.Length)
            {
                if (!inside)
                {
                    var openM = OpenSentinelRegex().Match(seg, cursor);
                    if (!openM.Success)
                        break;
                    inside = true;
                    cursor = openM.Index + openM.Length;
                    continue;
                }

                var closeM = CloseSentinelRegex().Match(seg, cursor);
                var openM2 = OpenSentinelRegex().Match(seg, cursor);
                if (openM2.Success && (!closeM.Success || openM2.Index < closeM.Index))
                {
                    sb.Append(seg, cursor, openM2.Index - cursor);
                    cursor = openM2.Index + openM2.Length;
                    continue;
                }
                if (closeM.Success)
                {
                    sb.Append(seg, cursor, closeM.Index - cursor);
                    inside = false;
                    cursor = closeM.Index + closeM.Length;
                    if (!hasOpen)
                        return sb.ToString();
                    continue;
                }
                sb.Append(seg, cursor, seg.Length - cursor);
                break;
            }
        }
        return sb.ToString();
    }

    internal static string NormalizeExpressSource(string source)
    {
        var segments = new List<(bool IsTok, string Text)>();
        int pos = 0;
        foreach (Match m in SqlCommentOrTokenRegex().Matches(source))
        {
            if (m.Index > pos)
                segments.Add((false, source[pos..m.Index]));
            if (m.Groups[1].Success)
                segments.Add((true, m.Groups[1].Value));
            else
                segments.Add((true, $"//{m.Groups[2].Value}"));
            pos = m.Index + m.Length;
        }
        if (pos < source.Length)
            segments.Add((false, source[pos..]));

        int depth = 0;
        var segDepths = new List<int[]>(segments.Count);
        foreach (var (isTok, seg) in segments)
        {
            if (isTok)
            {
                segDepths.Add([]);
                continue;
            }
            var depths = new int[seg.Length];
            for (int i = 0; i < seg.Length; i++)
            {
                depths[i] = depth;
                char ch = seg[i];
                if (ch is '(' or '[' or '{')
                    depth++;
                else if (ch is ')' or ']' or '}')
                    if (depth > 0) depth--;
            }
            segDepths.Add(depths);
        }

        var splitP2Starts = new HashSet<(int SegIdx, int Offset)>();
        for (int segIdx = 0; segIdx < segments.Count; segIdx++)
        {
            var (isTok, seg) = segments[segIdx];
            if (isTok) continue;
            var depths = segDepths[segIdx];
            foreach (Match sm in SplitLhsRegex().Matches(seg))
            {
                if (depths[sm.Groups[1].Index] == 0)
                    splitP2Starts.Add((segIdx, sm.Groups[3].Index));
            }
        }

        var directDeclared = new HashSet<string>(StringComparer.Ordinal);
        for (int segIdx = 0; segIdx < segments.Count; segIdx++)
        {
            var (isTok, seg) = segments[segIdx];
            if (isTok) continue;
            var depths = segDepths[segIdx];
            foreach (Match dm in DeclaredLhsRegex().Matches(seg))
            {
                var g1 = dm.Groups[1];
                if (depths[g1.Index] == 0 && !splitP2Starts.Contains((segIdx, g1.Index)))
                    directDeclared.Add(g1.Value);
            }
        }

        var declared = new HashSet<string>(directDeclared, StringComparer.Ordinal);
        for (int segIdx = 0; segIdx < segments.Count; segIdx++)
        {
            var (isTok, seg) = segments[segIdx];
            if (isTok) continue;
            var depths = segDepths[segIdx];
            foreach (Match sm in SplitLhsRegex().Matches(seg))
            {
                if (depths[sm.Groups[1].Index] == 0)
                {
                    var p1 = sm.Groups[1].Value.Trim();
                    var p2 = sm.Groups[3].Value;
                    if (!directDeclared.Contains(p1) && !directDeclared.Contains(p2))
                        declared.Add(p1 + p2);
                }
            }
        }

        var outSb = new StringBuilder();
        foreach (var (isTok, seg) in segments)
        {
            if (isTok)
            {
                outSb.Append(seg);
                continue;
            }

            var current = seg;
            current = SplitDataPathRegex().Replace(current, m =>
            {
                var p1 = m.Groups[1].Value;
                var nl = m.Groups[2].Value;
                var p2 = m.Groups[3].Value;
                var rest = current[(m.Index + m.Length)..];
                if (IdentOnlyRegex().IsMatch(p2) && AssignEqualsRegex().IsMatch(rest))
                    return m.Value;
                return $"{p1}{p2}{nl}";
            });

            current = SplitLhsRegex().Replace(current, m =>
            {
                var p1Raw = m.Groups[1].Value;
                var nl = m.Groups[2].Value;
                var p2 = m.Groups[3].Value;
                var p1 = p1Raw.Trim();
                if (!directDeclared.Contains(p1) && !directDeclared.Contains(p2))
                    return $"{p1Raw}{p2}{nl}";
                return m.Value;
            });

            current = SplitArgIdentRegex().Replace(current, m =>
            {
                var prefix = m.Groups[1].Value;
                var p1 = m.Groups[2].Value;
                var nl = m.Groups[3].Value;
                var p2 = m.Groups[4].Value;
                var joined = p1 + p2;
                if (declared.Contains(joined) && !declared.Contains(p1) && !declared.Contains(p2))
                    return $"{prefix}{joined}{nl}";
                return m.Value;
            });

            outSb.Append(current);
        }

        return outSb.ToString();
    }

    /// <summary>
    /// Compiles A2UI Express DSL source text into canonical A2UI JSON protocol messages.
    /// </summary>
    /// <param name="text">The Express DSL source text (with or without <c>&lt;a2ui&gt;</c> sentinel tags).</param>
    /// <param name="defaultSurfaceId">Default surface identifier used when statements omit an explicit <c>surface(...)</c> directive.</param>
    /// <param name="version">Optional target protocol version override.</param>
    /// <param name="isFinal"><c>true</c> for complete input requiring a root component or unit; <c>false</c> for partial streaming prefixes.</param>
    /// <returns>The compiled list of A2UI JSON message objects.</returns>
    public List<JsonObject> Compile(
        string text,
        string defaultSurfaceId = "default",
        string? version = null,
        bool isFinal = true)
    {
        var targetVersion = version is not null ? A2uiVersionExtensions.ToProtocolVersion(version).WireValue() : Version;
        var ctx = new CompileContext(targetVersion, allowPending: !isFinal);
        if (_catalogs.Count > 1 && !ctx.AtLeastV10)
        {
            throw new A2uiCatalogError(
                $"Several catalogs need A2UI v1.0 or later, but the target version is {targetVersion}.");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            if (isFinal)
                throw new ExpressParseError("Empty Express block.");
            return [];
        }

        var preprocessed = NormalizeExpressSource(StripSentinelTags(text));
        var statements = ExpressGrammarParser.ParseProgram(preprocessed);
        var units = CollectStatements(statements, defaultSurfaceId, ctx);
        if (units.Count == 0 && isFinal)
            throw new ExpressUndefinedRootError("root");

        var messages = new List<JsonObject>();
        foreach (var unit in units)
        {
            if (unit is DeleteSurfaceUnit delUnit)
            {
                messages.Add(new JsonObject
                {
                    ["version"] = ctx.Version,
                    ["deleteSurface"] = new JsonObject { ["surfaceId"] = delUnit.SurfaceId }
                });
            }
            else if (unit is StandaloneCallUnit callUnit)
            {
                messages.Add(CompileStandaloneCall(callUnit, ctx));
            }
            else if (unit is SurfaceScope scope)
            {
                var scopeMsgs = CompileCreateScope(scope, ctx);
                messages.AddRange(scopeMsgs);
            }
        }

        if (ctx.Version is "v0.8" or "0.8")
            return messages.Select(ConvertMessageToV08).ToList();

        return messages;
    }

    internal List<object> CollectStatements(
        List<StatementNode> statements,
        string defaultSurfaceId,
        CompileContext ctx)
    {
        var units = new List<object>();
        SurfaceScope? currentScope = null;

        SurfaceScope EnsureScope()
        {
            if (currentScope is null)
            {
                currentScope = new SurfaceScope(defaultSurfaceId);
                units.Add(currentScope);
            }
            return currentScope;
        }

        foreach (var stmt in statements)
        {
            if (stmt is AssignmentStatement assign)
            {
                var scope = EnsureScope();
                if (assign.IsPathTarget)
                {
                    var normPath = ExpressGrammarParser.NormalizePathToken(assign.Target);
                    scope.DataPathAssignments.Remove(normPath);
                    scope.DataPathAssignments[normPath] = assign.Value;
                }
                else
                {
                    if (ReservedVariableNames.Contains(assign.Target))
                    {
                        throw new ExpressValidationError(
                            $"Cannot assign to reserved identifier '{assign.Target}'.");
                    }
                    scope.RawSymbols[assign.Target] = assign.Value;
                }
            }
            else if (stmt is ExpressionStatement exprStmt)
            {
                if (exprStmt.Expression is not CallNode call)
                {
                    throw new ExpressValidationError(
                        $"Standalone expression must be a function call or surface directive, got: {DescribeExpressValue(exprStmt.Expression)}.");
                }

                if (call.Name is SurfaceStatement or CreateSurfaceStatement)
                {
                    currentScope = OpenSurfaceScope(call, defaultSurfaceId, ctx);
                    units.Add(currentScope);
                }
                else if (call.Name == DeleteSurfaceStatement)
                {
                    if (call.Args.Count > 1)
                        throw new ExpressValidationError($"{DeleteSurfaceStatement}() takes at most 1 positional argument (surfaceId).");
                    foreach (var kw in call.Kwargs.Keys)
                    {
                        if (kw != "surfaceId")
                            throw new ExpressValidationError($"Unsupported keyword '{kw}' in {DeleteSurfaceStatement}().");
                    }
                    var targetSid = StringCallArg(call, 0, "surfaceId", DeleteSurfaceStatement);
                    if (targetSid is null)
                        throw new ExpressValidationError("deleteSurface() requires the id of the surface to delete.");
                    units.Add(new DeleteSurfaceUnit(targetSid));
                    currentScope = null;
                }
                else
                {
                    var catId = call.Kwargs.GetValueOrDefault("catalogId") as string;
                    if (DefinesComponent(call.Name, catId))
                    {
                        throw new ExpressValidationError(
                            $"Component '{call.Name}' cannot be used as a standalone statement; assign it to a variable (e.g., 'root = {call.Name}(...)').");
                    }
                    units.Add(new StandaloneCallUnit(call, currentScope));
                }
            }
        }

        return units;
    }

    private SurfaceScope OpenSurfaceScope(CallNode node, string defaultSurfaceId, CompileContext ctx)
    {
        var statement = node.Name;
        if (node.Args.Count > 2)
        {
            throw new ExpressValidationError(
                $"{statement}() accepts at most 2 positional arguments (surfaceId, catalogId), got {node.Args.Count}.");
        }
        foreach (var k in node.Kwargs.Keys)
        {
            if (!SurfaceHeaderAllowedKeywords.Contains(k))
            {
                throw new ExpressValidationError(
                    $"Unsupported keyword argument '{k}' in {statement}(). Allowed keywords: {string.Join(", ", SurfaceHeaderAllowedKeywords)}.");
            }
        }

        var targetSurf = StringCallArg(node, 0, "surfaceId", statement) ?? defaultSurfaceId;
        var explicitCat = StringCallArg(node, 1, "catalogId", statement);
        if (explicitCat is not null)
            CheckHeaderCatalog(statement, explicitCat);

        bool? sendDataModel = null;
        if (node.Kwargs.TryGetValue(SendDataModelKey, out var sdmObj) && sdmObj is not null)
        {
            if (sdmObj is not bool sdmBool)
                throw new ExpressValidationError($"{SendDataModelKey} must be true or false, got: {statement}({SendDataModelKey}={sdmObj})");
            sendDataModel = sdmBool;
        }

        bool isUpdate = false;
        if (node.Kwargs.TryGetValue(UpdateKey, out var updObj) && updObj is not null)
        {
            if (updObj is not bool updBool)
                throw new ExpressValidationError($"{UpdateKey} must be true or false, got: {statement}({UpdateKey}={updObj})");
            isUpdate = updBool;
        }

        object? extensions = null;
        if (node.Kwargs.TryGetValue(ExtensionsKey, out var extVal))
        {
            if (!ctx.AtLeastV10)
            {
                throw new ExpressValidationError(
                    $"{statement}() sets extensions, which needs A2UI v1.0 or later (target version is {ctx.Version}).");
            }
            if (isUpdate)
            {
                throw new ExpressValidationError(
                    $"{statement}() with update=true does not accept extensions.");
            }
            extensions = extVal;
        }

        return new SurfaceScope(
            surfaceId: targetSurf,
            hasSurfaceDirective: true,
            sendDataModel: sendDataModel,
            isUpdate: isUpdate,
            extensions: extensions);
    }

    private void CheckHeaderCatalog(string statement, string explicitCat)
    {
        if (_catalogs.Count > 1)
        {
            throw new ExpressValidationError(
                $"{statement}() names catalog '{explicitCat}', but a surface names no catalog when several catalogs are active. Remove the catalog from the line and add catalogId only to components and function calls whose name several catalogs define.");
        }
        if (!Helpers.ContainsKey(explicitCat))
        {
            var available = string.Join(", ", _catalogs.Select(c => c.CatalogId));
            throw new ExpressValidationError(
                $"{statement}() specifies unknown catalogId '{explicitCat}'. Loaded catalogs: {available}.");
        }
    }

    private static string? StringCallArg(CallNode node, int posIndex, string kwName, string statement)
    {
        bool hasPos = posIndex < node.Args.Count && node.Args[posIndex] is not SkippedNode;
        bool hasKw = node.Kwargs.ContainsKey(kwName);
        if (hasPos && hasKw)
        {
            throw new ExpressValidationError(
                $"{statement}() specifies '{kwName}' both positionally and by keyword.");
        }
        if (!hasPos && !hasKw)
            return null;

        var raw = hasPos ? node.Args[posIndex] : node.Kwargs[kwName];
        if (raw is not string s || string.IsNullOrEmpty(s))
        {
            throw new ExpressValidationError(
                $"{statement}() '{kwName}' must be a non-empty string, got: {DescribeExpressValue(raw)}.");
        }
        return s;
    }

    internal void SeedScopeComponentIds(SurfaceScope scope, CompileContext ctx)
    {
        ctx.UsedIds.Clear();
        foreach (var (varName, ast) in scope.RawSymbols)
        {
            if (ast is not CallNode call) continue;
            var compCatId = call.Kwargs.GetValueOrDefault("catalogId") as string;
            if (DefinesComponent(call.Name, compCatId))
            {
                var compId = ResolveComponentId(varName, call, ctx.AtLeastV10);
                if (!ctx.UsedIds.Add(compId))
                    throw new ExpressValidationError($"Duplicate component ID '{compId}'.");
            }
        }
    }

    private List<JsonObject> CompileComponents(SurfaceScope scope, CompileContext ctx)
    {
        SeedScopeComponentIds(scope, ctx);
        ctx.ReferencedVars.Clear();
        var compiledComponents = new List<JsonObject>();
        foreach (var (varName, ast) in scope.RawSymbols)
        {
            var compDict = CompileAstNode(varName, ast, scope.RawSymbols, ctx);
            if (compDict is not null)
            {
                compiledComponents.Add(compDict);
                compiledComponents.AddRange(ctx.ExtraComponents);
                ctx.ExtraComponents = [];
            }
        }
        return compiledComponents;
    }

    internal JsonNode? CompileDataValue(SurfaceScope scope, object? astVal, CompileContext ctx) =>
        CompileValue(astVal, scope.RawSymbols, ctx);

    private List<JsonObject> CompileCreateScope(SurfaceScope scope, CompileContext ctx)
    {
        var compiledComponents = CompileComponents(scope, ctx);
        var surfId = scope.SurfaceId;
        bool isCreate = !scope.IsUpdate && compiledComponents.Any(c => c["id"]?.GetValue<string>() == "root");

        if (!isCreate)
        {
            if (scope.Extensions is not null)
            {
                throw new ExpressValidationError(
                    "surface() extensions require a surface-creating scope with a root component.");
            }
            var dataUpdates = new List<JsonObject>();
            foreach (var (pathName, astVal) in scope.DataPathAssignments)
            {
                var pointer = ToJsonPointer(pathName);
                var compiledVal = CompileDataValue(scope, astVal, ctx);
                if (pointer == "/" && compiledVal is not JsonObject)
                {
                    throw new ExpressValidationError(
                        $"Cannot assign a non-map value to the root data path '$/' (got {compiledVal?.GetType().Name ?? "null"}).");
                }
                dataUpdates.Add(new JsonObject
                {
                    ["version"] = ctx.Version,
                    ["updateDataModel"] = new JsonObject
                    {
                        ["surfaceId"] = surfId,
                        ["path"] = pointer,
                        ["value"] = compiledVal?.DeepClone()
                    }
                });
            }
            if (compiledComponents.Count == 0)
            {
                if (dataUpdates.Count > 0)
                    return dataUpdates;
                throw new ExpressUndefinedRootError("root");
            }

            var compArr = new JsonArray();
            foreach (var c in compiledComponents)
                compArr.Add(c.DeepClone());

            var result = new List<JsonObject>
            {
                new()
                {
                    ["version"] = ctx.Version,
                    ["updateComponents"] = new JsonObject
                    {
                        ["surfaceId"] = surfId,
                        ["components"] = compArr
                    }
                }
            };
            result.AddRange(dataUpdates);
            return result;
        }

        var dataModel = new JsonObject();
        foreach (var (pathName, astVal) in scope.DataPathAssignments)
        {
            var compiledVal = CompileDataValue(scope, astVal, ctx);
            SetNestedPath(dataModel, pathName, compiledVal);
        }

        return BuildCreateMessages(scope, compiledComponents, dataModel, ctx);
    }

    internal List<JsonObject> BuildCreateMessages(
        SurfaceScope scope,
        List<JsonObject> compiledComponents,
        JsonObject dataModel,
        CompileContext ctx)
    {
        var surfId = scope.SurfaceId;
        var create = new JsonObject { ["surfaceId"] = surfId };
        var catId = CatalogHelpers.SurfaceCatalogId(_catalogs);
        if (catId is not null)
            create["catalogId"] = catId;
        if (scope.SendDataModel.HasValue)
            create[SendDataModelKey] = scope.SendDataModel.Value;
        if (scope.Extensions is not null)
        {
            var compiledExt = CompileExtensions(scope.Extensions, scope.RawSymbols, "surface()", ctx);
            create["metadata"] = new JsonObject { ["extensions"] = compiledExt };
        }

        var compArr = new JsonArray();
        foreach (var c in compiledComponents)
            compArr.Add(c.DeepClone());

        if (ctx.AtLeastV10)
        {
            create["components"] = compArr;
            if (dataModel.Count > 0)
                create["dataModel"] = dataModel.DeepClone();
            return [new JsonObject { ["version"] = ctx.Version, ["createSurface"] = create }];
        }

        var messages = new List<JsonObject>
        {
            new() { ["version"] = ctx.Version, ["createSurface"] = create },
            new()
            {
                ["version"] = ctx.Version,
                ["updateComponents"] = new JsonObject
                {
                    ["surfaceId"] = surfId,
                    ["components"] = compArr
                }
            }
        };
        if (dataModel.Count > 0)
        {
            messages.Add(new JsonObject
            {
                ["version"] = ctx.Version,
                ["updateDataModel"] = new JsonObject
                {
                    ["surfaceId"] = surfId,
                    ["path"] = "/",
                    ["value"] = dataModel.DeepClone()
                }
            });
        }
        return messages;
    }

    internal JsonObject CompileStandaloneCall(StandaloneCallUnit unit, CompileContext ctx)
    {
        if (!ctx.AtLeastV10)
            throw new ExpressValidationError($"Standalone function calls are not supported in A2UI {ctx.Version}");

        ctx.CallCounter++;
        var node = unit.Node;
        var functionCallId = $"call_{ctx.CallCounter}";
        if (node.Kwargs.ContainsKey(FunctionCallIdKey))
        {
            var kwargs = new Dictionary<string, object?>(node.Kwargs, StringComparer.Ordinal);
            var explicitId = kwargs[FunctionCallIdKey];
            kwargs.Remove(FunctionCallIdKey);
            if (explicitId is not string eidStr || string.IsNullOrEmpty(eidStr))
                throw new ExpressValidationError($"{FunctionCallIdKey} must be a non-empty string, got: {DescribeExpressValue(explicitId)}");
            functionCallId = eidStr;
            node = node with { Kwargs = kwargs };
        }
        if (node.Name.StartsWith('@'))
        {
            throw new ExpressValidationError(
                $"System function '{node.Name}' cannot be called as a standalone statement, since a renderer function call names a catalog function.");
        }

        var rawSyms = unit.Scope?.RawSymbols ?? new Dictionary<string, object?>(StringComparer.Ordinal);
        var compiledVal = CompileValue(node, rawSyms, ctx) as JsonObject;
        if (compiledVal is null || !compiledVal.ContainsKey(ctx.CallKey))
        {
            throw new ExpressValidationError(
                $"Standalone statement did not compile to a valid function call: {compiledVal}");
        }

        var catId = compiledVal["catalogId"]?.GetValue<string>() ?? _catalogs[0].CatalogId;
        var callFn = new JsonObject
        {
            ["catalogId"] = catId,
            [ctx.CallKey] = compiledVal[ctx.CallKey]?.DeepClone(),
            ["args"] = compiledVal["args"]?.DeepClone() ?? new JsonObject()
        };

        return new JsonObject
        {
            ["version"] = ctx.Version,
            ["callRendererFunction"] = new JsonObject
            {
                ["functionCallId"] = functionCallId,
                ["callFunction"] = callFn
            }
        };
    }

    internal JsonObject? CompileAstNode(
        string varName,
        object? ast,
        Dictionary<string, object?> rawSymbols,
        CompileContext ctx)
    {
        if (ast is not CallNode call)
            return null;

        var compName = call.Name;
        var kwargs = new Dictionary<string, object?>(call.Kwargs, StringComparer.Ordinal);

        if (compName.StartsWith('@'))
        {
            GetSystemFunctionHelper(compName, kwargs, ctx);
            return null;
        }

        var compCatId = ExtractComponentCatalogId(compName, kwargs);
        if (IsNonComponentCall(compName, compCatId))
            return null;

        var (compHelper, writeCatId) = Resolve("component", compName, compCatId, ctx, $"Component '{compName}'", "component");
        var properties = compHelper.GetComponentProperties(compName);
        var compId = ResolveComponentId(varName, call, ctx.AtLeastV10);
        kwargs.Remove(IdKey);

        var rawExtensions = ExtractEnvelopeExtensions(properties, kwargs);
        var compDict = CreateComponentDictionary(compId, compName, writeCatId, rawExtensions, rawSymbols, ctx);

        var customEnvelope = compHelper.GetCustomEnvelopeProperties(compName);
        var (propArgPairs, rawChecks) = CollectComponentPropertyArguments(
            compId, compName, compHelper, properties, customEnvelope, call.Args, kwargs);

        var siblingValuePath = CompileComponentProperties(
            compDict, compId, compName, compHelper, properties, propArgPairs, rawSymbols, ctx);

        CompileComponentChecks(compDict, compName, compHelper, properties, rawChecks, siblingValuePath, rawSymbols, ctx);
        ValidateRequiredComponentProperties(compDict, compName, compHelper, customEnvelope);

        return compDict;
    }

    private static string? ExtractComponentCatalogId(string compName, Dictionary<string, object?> kwargs)
    {
        if (!kwargs.TryGetValue("catalogId", out var catIdObj))
            return null;

        kwargs.Remove("catalogId");
        if (catIdObj is not string cidStr || string.IsNullOrEmpty(cidStr))
            throw new ExpressValidationError($"Component '{compName}' catalogId must be a non-empty string.");

        return cidStr;
    }

    private bool IsNonComponentCall(string compName, string? compCatId) =>
        !DefinesComponent(compName, compCatId) &&
        ((compName is "Event" or "_template" && compCatId is null) || DefinesFunction(compName, compCatId));

    private static object? ExtractEnvelopeExtensions(IReadOnlyList<string> properties, Dictionary<string, object?> kwargs)
    {
        if (!properties.Contains(ExtensionsKey, StringComparer.Ordinal) && kwargs.TryGetValue(ExtensionsKey, out var extObj))
        {
            kwargs.Remove(ExtensionsKey);
            return extObj;
        }

        return null;
    }

    private JsonObject CreateComponentDictionary(
        string compId,
        string compName,
        string? writeCatId,
        object? rawExtensions,
        Dictionary<string, object?> rawSymbols,
        CompileContext ctx)
    {
        var compDict = new JsonObject
        {
            ["id"] = compId,
            ["component"] = compName
        };

        if (writeCatId is not null)
            compDict[ComponentEnvelope.EnvelopeKey("catalogId", ctx.AtLeastV10)] = writeCatId;

        if (rawExtensions is not null)
        {
            var compiledExt = CompileExtensions(rawExtensions, rawSymbols, $"Component '{compName}'", ctx);
            compDict[ComponentEnvelope.EnvelopeKey("metadata", ctx.AtLeastV10)] = new JsonObject
            {
                ["extensions"] = compiledExt
            };
        }

        return compDict;
    }

    private static (List<(string PropName, object? ArgVal)> PropArgPairs, List<CheckNode> RawChecks) CollectComponentPropertyArguments(
        string compId,
        string compName,
        CatalogSchemaHelper compHelper,
        IReadOnlyList<string> properties,
        IReadOnlySet<string> customEnvelope,
        List<object?> args,
        Dictionary<string, object?> kwargs)
    {
        var nonCheckProperties = customEnvelope.Contains("checks")
            ? properties.ToList()
            : properties.Where(p => p != "checks").ToList();
        var rawChecks = new List<CheckNode>();
        var posArgs = new List<object?>();

        foreach (var arg in args)
        {
            if (IsCheckExpression(arg, out var extractedChecks))
            {
                rawChecks.AddRange(extractedChecks);
                continue;
            }
            posArgs.Add(arg);
        }

        var propArgPairs = BindPositionalArguments(
            compId, compName, compHelper, posArgs, nonCheckProperties, kwargs);

        foreach (var (k, v) in kwargs)
        {
            if (IsCheckExpression(v, out var extractedChecks))
            {
                rawChecks.AddRange(extractedChecks);
                continue;
            }
            propArgPairs.Add((k, v));
        }

        return (propArgPairs, rawChecks);
    }

    private static List<(string PropName, object? ArgVal)> BindPositionalArguments(
        string compId,
        string compName,
        CatalogSchemaHelper compHelper,
        List<object?> posArgs,
        List<string> nonCheckProperties,
        Dictionary<string, object?> kwargs)
    {
        var requiredProps = new HashSet<string>(compHelper.GetComponentRequired(compName), StringComparer.Ordinal);
        var propArgPairs = new List<(string PropName, object? ArgVal)>(posArgs.Count + kwargs.Count);
        int propIdx = 0;

        for (int argIdx = 0; argIdx < posArgs.Count; argIdx++)
        {
            var arg = posArgs[argIdx];
            if (propIdx >= nonCheckProperties.Count)
            {
                throw new ExpressValidationError(
                    $"{compName} takes at most {nonCheckProperties.Count} positional arguments ({string.Join(", ", nonCheckProperties)}), but component '{compId}' passes {posArgs.Count}.");
            }

            propIdx = ResolvePositionalPropertyIndex(
                compName, compHelper, arg, argIdx, posArgs.Count, propIdx, nonCheckProperties, kwargs, requiredProps);

            propArgPairs.Add((nonCheckProperties[propIdx], arg));
            propIdx++;
        }

        return propArgPairs;
    }

    private static int ResolvePositionalPropertyIndex(
        string compName,
        CatalogSchemaHelper compHelper,
        object? arg,
        int argIdx,
        int posArgCount,
        int propIdx,
        List<string> nonCheckProperties,
        Dictionary<string, object?> kwargs,
        HashSet<string> requiredProps)
    {
        if (arg is not (long or double or int) ||
            compHelper.AcceptsNumber(compHelper.GetPropertySchema(compName, nonCheckProperties[propIdx])))
        {
            return propIdx;
        }

        if (argIdx == posArgCount - 1 &&
            TryFindSingleNumericSkipTarget(compName, compHelper, propIdx, nonCheckProperties, kwargs, requiredProps, out int targetIdx))
        {
            return targetIdx;
        }

        if (!requiredProps.Contains(nonCheckProperties[propIdx]) && compHelper.CommonTypesLoaded)
        {
            throw new ExpressValidationError(
                $"Positional argument {argIdx + 1} for component '{compName}' is a number, which is not valid for optional property '{nonCheckProperties[propIdx]}'.");
        }

        return propIdx;
    }

    private static bool TryFindSingleNumericSkipTarget(
        string compName,
        CatalogSchemaHelper compHelper,
        int propIdx,
        List<string> nonCheckProperties,
        Dictionary<string, object?> kwargs,
        HashSet<string> requiredProps,
        out int targetIdx)
    {
        targetIdx = -1;
        int matchCount = 0;

        for (int laterIdx = propIdx + 1; laterIdx < nonCheckProperties.Count; laterIdx++)
        {
            var laterProp = nonCheckProperties[laterIdx];
            if (!kwargs.ContainsKey(laterProp) &&
                compHelper.AcceptsNumber(compHelper.GetPropertySchema(compName, laterProp)))
            {
                targetIdx = laterIdx;
                matchCount++;
            }
        }

        if (matchCount != 1)
            return false;

        for (int idx = propIdx; idx < targetIdx; idx++)
        {
            if (requiredProps.Contains(nonCheckProperties[idx]) ||
                compHelper.GetPropertyEnum(compName, nonCheckProperties[idx]).Count == 0)
            {
                return false;
            }
        }

        return true;
    }

    private JsonObject? CompileComponentProperties(
        JsonObject compDict,
        string compId,
        string compName,
        CatalogSchemaHelper compHelper,
        IReadOnlyList<string> properties,
        List<(string PropName, object? ArgVal)> propArgPairs,
        Dictionary<string, object?> rawSymbols,
        CompileContext ctx)
    {
        JsonObject? siblingValuePath = null;
        var seenProperties = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (propName, arg) in propArgPairs)
        {
            if (!properties.Contains(propName, StringComparer.Ordinal))
                throw new ExpressUnknownPropertyError(compName, propName, properties);
            if (!seenProperties.Add(propName))
                throw new ExpressDuplicatePropertyError(compName, propName);
            if (arg is SkippedNode)
                continue;

            var mappedVal = CompileSingleComponentProperty(
                compId, compName, propName, arg, compHelper, rawSymbols, ctx);

            if (mappedVal is not null)
                compDict[propName] = mappedVal;

            if (propName == "value" && ResolvesToPath(arg, rawSymbols) && mappedVal is JsonObject pathObj)
                siblingValuePath = pathObj;
        }

        return siblingValuePath;
    }

    private JsonNode? CompileSingleComponentProperty(
        string compId,
        string compName,
        string propName,
        object? arg,
        CatalogSchemaHelper compHelper,
        Dictionary<string, object?> rawSymbols,
        CompileContext ctx)
    {
        var propSchema = compHelper.GetPropertySchema(compName, propName);
        var propType = ResolvePropertyType(compHelper, compName, propName);

        var mappedVal = CompileValue(
            arg,
            rawSymbols,
            ctx,
            isAction: CatalogSchemaHelper.IsActionSlot(propSchema),
            parentId: compId,
            parentProp: propName,
            allowComponentRef: propType == "Child",
            allowListComponentRefs: propType == "ChildList" && arg is List<object?>,
            slot: propSchema is not null ? new ValueSlot(propSchema, compHelper) : null);

        if (propSchema is not null &&
            HasDatabinding(arg, rawSymbols) &&
            !AllowsDatabindingAtAst(arg, propSchema, compHelper, rawSymbols, ctx.PathKey))
        {
            throw new ExpressForbiddenDatabindingError(compName, propName);
        }

        if (propSchema is not null &&
            mappedVal is JsonArray mappedArr &&
            SchemaExpectsOptionObjects(propSchema))
        {
            mappedVal = ExpandShorthandOptionObjects(mappedArr);
        }

        ValidatePropertyEnumValue(compName, propName, mappedVal, compHelper);
        return mappedVal;
    }

    private static string? ResolvePropertyType(CatalogSchemaHelper compHelper, string compName, string propName)
    {
        var propType = compHelper.GetPropertyType(compName, propName);
        if (propType is null && !compHelper.CommonTypesLoaded)
        {
            return propName switch
            {
                "child" => "Child",
                "children" => "ChildList",
                _ => null
            };
        }

        return propType;
    }

    private static JsonArray ExpandShorthandOptionObjects(JsonArray mappedArr)
    {
        var convertedArr = new JsonArray();
        foreach (var opt in mappedArr)
        {
            if (opt is JsonValue jv && jv.TryGetValue<string>(out var optStr))
                convertedArr.Add((JsonNode)new JsonObject { ["label"] = optStr, ["value"] = optStr });
            else
                convertedArr.Add(opt?.DeepClone());
        }

        return convertedArr;
    }

    private static void ValidatePropertyEnumValue(
        string compName,
        string propName,
        JsonNode? mappedVal,
        CatalogSchemaHelper compHelper)
    {
        var enumVals = compHelper.GetPropertyEnum(compName, propName);
        if (enumVals.Count == 0 || mappedVal is not JsonValue mappedJv)
            return;

        if (enumVals.Any(ev => JsonNode.DeepEquals(ev, mappedJv)))
            return;

        var allowedStr = "[" + string.Join(", ", enumVals.Select(e => e is JsonValue ejv && ejv.TryGetValue<string>(out var es) ? $"'{es}'" : e?.ToJsonString() ?? "null")) + "]";
        var valStr = mappedJv.TryGetValue<string>(out var ms) ? ms : mappedJv.ToJsonString();
        throw new ExpressValidationError(
            $"Value '{valStr}' is not a valid enum choice for property '{propName}' of component '{compName}'. Allowed values are: {allowedStr}");
    }

    private void CompileComponentChecks(
        JsonObject compDict,
        string compName,
        CatalogSchemaHelper compHelper,
        IReadOnlyList<string> properties,
        List<CheckNode> rawChecks,
        JsonObject? siblingValuePath,
        Dictionary<string, object?> rawSymbols,
        CompileContext ctx)
    {
        if (rawChecks.Count == 0)
            return;

        if (!properties.Contains("checks", StringComparer.Ordinal) &&
            !compHelper.ComponentIsCheckable.GetValueOrDefault(compName))
        {
            throw new ExpressValidationError(
                $"Component '{compName}' does not declare a 'checks' property, so it cannot take checks.");
        }

        ctx.ActiveValuePath = siblingValuePath;
        try
        {
            var compiledChecks = new JsonArray();
            foreach (var rc in rawChecks)
            {
                var (condition, message) = CompileCheck(rc, rawSymbols, ctx);
                compiledChecks.Add((JsonNode)new JsonObject
                {
                    ["condition"] = condition,
                    ["message"] = message
                });
            }

            if (compiledChecks.Count > 0)
                compDict[ComponentEnvelope.EnvelopeKey("checks", ctx.AtLeastV10)] = compiledChecks;
        }
        finally
        {
            ctx.ActiveValuePath = null;
        }
    }

    private static void ValidateRequiredComponentProperties(
        JsonObject compDict,
        string compName,
        CatalogSchemaHelper compHelper,
        IReadOnlySet<string> customEnvelope)
    {
        foreach (var reqProp in compHelper.GetComponentRequired(compName))
        {
            if (!compDict.ContainsKey(reqProp) &&
                (reqProp is not ("checks" or "@checks") || customEnvelope.Contains(reqProp)))
            {
                throw new ExpressValidationError(
                    $"Component '{compName}' missing required property '{reqProp}'.");
            }
        }
    }

    private (JsonObject Condition, string Message) CompileCheck(
        CheckNode rc,
        Dictionary<string, object?> rawSymbols,
        CompileContext ctx,
        bool isAction = false)
    {
        var checkName = rc.Name;
        var explicitArgs = new List<object?>();
        string? chkCatId = null;

        foreach (var argItem in rc.Args)
        {
            if (argItem is Dictionary<string, object?> dict && dict.ContainsKey("catalogId"))
            {
                var otherKeys = dict.Keys.Where(k => k != "catalogId").ToList();
                if (otherKeys.Count > 0)
                {
                    throw new ExpressValidationError(
                        $"Unsupported key(s) in check options for '?{checkName}': {string.Join(", ", otherKeys)}. Only 'catalogId' is allowed.");
                }
                if (dict["catalogId"] is not string cidStr || string.IsNullOrEmpty(cidStr))
                {
                    throw new ExpressValidationError(
                        $"Check '{checkName}' catalogId must be a string, got: {DescribeExpressValue(dict["catalogId"])}");
                }
                if (chkCatId is not null && chkCatId != cidStr)
                {
                    throw new ExpressValidationError(
                        $"Check '?{checkName}' specifies conflicting catalogId values.");
                }
                chkCatId = cidStr;
                continue;
            }
            explicitArgs.Add(argItem);
        }

        var (chkHelper, writeCatId) = Resolve("function", checkName, chkCatId, ctx, $"Check '{checkName}'", "check function");
        var checkProps = chkHelper.GetFunctionProperties(checkName);
        var messageVal = $"{char.ToUpperInvariant(checkName[0])}{checkName[1..].ToLowerInvariant()} check failed";
        var compiledArgs = new JsonObject();

        bool isValueInjected = false;
        if (checkProps.Count > 0 && checkProps[0] == "value")
        {
            bool hasExplicitBinding = explicitArgs.Count > 0 && explicitArgs[0] is PathNode;
            if (!hasExplicitBinding && ctx.ActiveValuePath is not null)
            {
                compiledArgs["value"] = ctx.ActiveValuePath.DeepClone();
                isValueInjected = true;
            }
        }

        int startPropIdx = isValueInjected ? 1 : 0;
        for (int cIdx = 0; cIdx < explicitArgs.Count; cIdx++)
        {
            var cArg = explicitArgs[cIdx];
            int propTargetIdx = cIdx + startPropIdx;
            if (propTargetIdx >= checkProps.Count)
            {
                if (cArg is string msgStr)
                    messageVal = msgStr;
                continue;
            }
            var propName = checkProps[propTargetIdx];
            var propSchema = chkHelper.GetFunctionPropertySchema(checkName, propName);
            if (cArg is string strArg &&
                propSchema?["type"] is JsonValue tv &&
                tv.TryGetValue<string>(out var propType) &&
                propType is "integer" or "number" or "boolean")
            {
                messageVal = strArg;
                break;
            }
            if (cArg is SkippedNode)
                continue;
            compiledArgs[propName] = CompileValue(cArg, rawSymbols, ctx, isAction);
        }

        var condition = new JsonObject { [ctx.CallKey] = checkName };
        if (writeCatId is not null)
            condition["catalogId"] = writeCatId;
        condition["args"] = compiledArgs;
        return (condition, messageVal);
    }

    private JsonObject CompileEventCall(
        CallNode val,
        Dictionary<string, object?> rawSymbols,
        CompileContext ctx)
    {
        var fnArgs = val.Args;
        var fnKwargs = val.Kwargs;

        if (fnArgs.Count > 2)
        {
            throw new ExpressValidationError(
                $"Event accepts at most 2 positional arguments (name, context), got {fnArgs.Count}.");
        }
        foreach (var key in fnKwargs.Keys)
        {
            if (!EventKeywords.Contains(key))
                throw new ExpressInvalidParamError("Event", key, EventKeywords);
        }
        if (fnArgs.Count == 2 && fnKwargs.ContainsKey("context"))
            throw new ExpressDuplicateParamError("Event", "context");

        var compiledEventName = fnArgs.Count > 0
            ? CompileValue(fnArgs[0], rawSymbols, ctx)
            : JsonValue.Create("");
        var eventDict = new JsonObject { ["name"] = compiledEventName };

        if (fnKwargs.TryGetValue("userMessage", out var umRaw))
        {
            if (!ctx.AtLeastV10)
            {
                throw new ExpressValidationError(
                    $"Event userMessage requires protocol v1.0 or later; the target version {ctx.Version} has no userMessage field.");
            }
            var userMessage = CompileValue(umRaw, rawSymbols, ctx);
            bool isString = userMessage is JsonValue jv && jv.TryGetValue<string>(out _);
            bool isBindingOrCall = userMessage is JsonObject uo &&
                                   (uo.ContainsKey(ctx.PathKey) || uo.ContainsKey(ctx.CallKey));
            if (!isString && !isBindingOrCall)
            {
                throw new ExpressValidationError(
                    $"Event userMessage must be a string, a $path data binding or a function call, got {DescribeExpressValue(umRaw)}.");
            }
            eventDict["userMessage"] = userMessage;
        }

        object? contextNode;
        if (fnArgs.Count == 2)
            contextNode = fnArgs[1];
        else if (fnKwargs.TryGetValue("context", out var ctxKw))
            contextNode = ctxKw;
        else
            return new JsonObject { ["event"] = eventDict };

        var rawContext = CompileValue(contextNode, rawSymbols, ctx);
        var compiledContext = new JsonObject();
        if (rawContext is JsonObject ctxObj)
        {
            foreach (var (k, v) in ctxObj)
                compiledContext[k] = v?.DeepClone();
        }
        else if (rawContext is JsonArray ctxArr)
        {
            foreach (var item in ctxArr.OfType<JsonObject>())
            {
                foreach (var (k, v) in item)
                    compiledContext[k] = v?.DeepClone();
            }
        }
        eventDict["context"] = compiledContext;
        return new JsonObject { ["event"] = eventDict };
    }

    internal JsonNode? CompileValue(
        object? val,
        Dictionary<string, object?> rawSymbols,
        CompileContext ctx,
        bool isAction = false,
        string? parentId = null,
        string? parentProp = null,
        int? listIndex = null,
        bool allowComponentRef = false,
        bool allowListComponentRefs = false,
        ValueSlot? slot = null)
    {
        if (val is PathNode pathNode)
            return new JsonObject { [ctx.PathKey] = pathNode.Path };

        if (val is VariableNode varNode)
        {
            var refName = varNode.Name;
            ctx.ReferencedVars.Add(refName);
            if (!rawSymbols.TryGetValue(refName, out var symbolVal))
            {
                if (!allowComponentRef)
                {
                    if (ctx.AllowPending)
                        throw new PendingVariableException(refName);
                    throw new ExpressValidationError($"Variable '{refName}' is not assigned in surface.");
                }
                return JsonValue.Create(refName);
            }

            if (symbolVal is CallNode symCall)
            {
                var symCatId = symCall.Kwargs.GetValueOrDefault("catalogId") as string;
                if (DefinesComponent(symCall.Name, symCatId))
                    return JsonValue.Create(ResolveComponentId(refName, symCall, ctx.AtLeastV10));
            }
            if (ctx.Resolving.Contains(refName))
                throw new ExpressValidationError($"Variable '{refName}' refers to itself through its own value.");

            ctx.Resolving.Add(refName);
            try
            {
                return CompileValue(
                    symbolVal,
                    rawSymbols,
                    ctx,
                    isAction,
                    allowComponentRef: allowComponentRef,
                    allowListComponentRefs: allowListComponentRefs,
                    slot: slot);
            }
            finally
            {
                ctx.Resolving.Remove(refName);
            }
        }

        if (val is CheckNode checkNode)
        {
            var (condition, _) = CompileCheck(checkNode, rawSymbols, ctx, isAction);
            return condition;
        }

        if (val is CallNode callNode)
        {
            return CompileCall(callNode, rawSymbols, ctx, isAction, parentId, parentProp, listIndex);
        }

        if (val is SkippedNode)
            throw new ExpressValidationError("'_' can only stand in for an argument.");

        if (val is Dictionary<string, object?> dict)
        {
            var dictRes = new JsonObject();
            foreach (var (k, v) in dict)
            {
                var entrySlot = PropertySlot(slot, k);
                var entryRefType = entrySlot is not null ? SchemaRefType(entrySlot.Schema) : null;
                if (entryRefType is null && entrySlot is not null && !entrySlot.Helper.CommonTypesLoaded)
                {
                    if (k == "child") entryRefType = "Child";
                    else if (k == "children") entryRefType = "ChildList";
                }
                bool entryIsAction = isAction || (entrySlot is not null && CatalogSchemaHelper.IsActionSlot(entrySlot.Schema));
                dictRes[k] = CompileValue(
                    v,
                    rawSymbols,
                    ctx,
                    entryIsAction,
                    allowComponentRef: entryRefType == "Child",
                    allowListComponentRefs: entryRefType == "ChildList" && v is List<object?>,
                    slot: entrySlot);
            }
            return dictRes;
        }

        if (val is List<object?> list)
        {
            var itemSlot = ItemSlot(slot);
            var itemRefType = itemSlot is not null ? SchemaRefType(itemSlot.Schema) : null;
            bool itemIsAction = isAction || (itemSlot is not null && CatalogSchemaHelper.IsActionSlot(itemSlot.Schema));
            var arrRes = new JsonArray();
            for (int idx = 0; idx < list.Count; idx++)
            {
                arrRes.Add(CompileValue(
                    list[idx],
                    rawSymbols,
                    ctx,
                    itemIsAction,
                    parentId: parentId,
                    parentProp: parentProp,
                    listIndex: idx,
                    allowComponentRef: allowListComponentRefs || itemRefType == "Child",
                    slot: itemSlot));
            }
            return arrRes;
        }

        return val switch
        {
            null => null,
            string s => JsonValue.Create(s),
            bool b => JsonValue.Create(b),
            long l => JsonValue.Create(l),
            int i => JsonValue.Create(i),
            double d => JsonValue.Create(d),
            JsonNode jn => jn.DeepClone(),
            _ => JsonValue.Create(val.ToString())
        };
    }

    private JsonNode? CompileCall(
        CallNode val,
        Dictionary<string, object?> rawSymbols,
        CompileContext ctx,
        bool isAction,
        string? parentId,
        string? parentProp,
        int? listIndex)
    {
        var fnName = val.Name;
        var fnArgs = val.Args;
        var rawKwargs = new Dictionary<string, object?>(val.Kwargs, StringComparer.Ordinal);

        if (fnName == "_template")
        {
            if (fnArgs.Count < 2)
                throw new ExpressParseError("_template helper requires exactly 2 arguments: path and templateComponent.");
            var pathVal = CompileValue(fnArgs[0], rawSymbols, ctx, isAction);
            var templatePath = ExtractBindingPath(pathVal, ctx.PathKey);
            if (templatePath is null)
            {
                throw new ExpressParseError(
                    $"The first argument to _template must be a dynamic data binding path (prefixed by $), got: {fnArgs[0]}");
            }
            var compIdVal = CompileValue(fnArgs[1], rawSymbols, ctx, isAction, allowComponentRef: true);
            return new JsonObject
            {
                ["path"] = templatePath,
                ["componentId"] = compIdVal
            };
        }

        if (fnName == "Event")
            return CompileEventCall(val, rawSymbols, ctx);

        if (fnName.StartsWith('@'))
            return CompileSystemCall(fnName, fnArgs, rawKwargs, rawSymbols, ctx, isAction);

        string? callCatId = null;
        if (rawKwargs.TryGetValue("catalogId", out var catObj))
        {
            rawKwargs.Remove("catalogId");
            if (catObj is not string cidStr || string.IsNullOrEmpty(cidStr))
                throw new ExpressValidationError($"Call '{fnName}' catalogId must be a non-empty string.");
            callCatId = cidStr;
        }

        if (DefinesComponent(fnName, callCatId))
        {
            string inlineId;
            if (!string.IsNullOrEmpty(parentId) && !string.IsNullOrEmpty(parentProp))
            {
                inlineId = listIndex.HasValue
                    ? $"{parentId}_{parentProp}_{listIndex.Value}"
                    : $"{parentId}_{parentProp}";
            }
            else
            {
                ctx.InlineCounter++;
                inlineId = $"_inline_{ctx.InlineCounter}";
            }

            var actualId = ResolveComponentId(inlineId, val, ctx.AtLeastV10);
            if (!ctx.UsedIds.Add(actualId))
                throw new ExpressValidationError($"Duplicate component ID '{actualId}'.");

            var prevExtras = ctx.ExtraComponents;
            ctx.ExtraComponents = [];
            var compiledInline = CompileAstNode(inlineId, val, rawSymbols, ctx);
            var childExtras = ctx.ExtraComponents;
            ctx.ExtraComponents = prevExtras;
            if (compiledInline is not null)
            {
                ctx.ExtraComponents.Add(compiledInline);
                ctx.ExtraComponents.AddRange(childExtras);
                return JsonValue.Create(compiledInline["id"]!.GetValue<string>());
            }
            return JsonValue.Create(inlineId);
        }

        var (callHelper, writeCatId) = Resolve("function", fnName, callCatId, ctx, $"Call '{fnName}'", "function");
        var compiledArgs = CompileCallArgs(callHelper, fnName, fnArgs, rawKwargs, rawSymbols, ctx, isAction);

        var resExpr = new JsonObject { [ctx.CallKey] = fnName };
        if (writeCatId is not null)
            resExpr["catalogId"] = writeCatId;
        resExpr["args"] = compiledArgs;

        if (isAction)
            return new JsonObject { ["functionCall"] = resExpr };
        return resExpr;
    }

    private JsonObject CompileSystemCall(
        string fnName,
        List<object?> fnArgs,
        Dictionary<string, object?> rawKwargs,
        Dictionary<string, object?> rawSymbols,
        CompileContext ctx,
        bool isAction)
    {
        var helper = GetSystemFunctionHelper(fnName, rawKwargs, ctx);
        var compiledArgs = CompileCallArgs(helper, fnName, fnArgs, rawKwargs, rawSymbols, ctx, isAction);
        var resExpr = new JsonObject { [ctx.CallKey] = fnName };
        if (compiledArgs.Count > 0)
            resExpr["args"] = compiledArgs;
        if (isAction)
            return new JsonObject { ["functionCall"] = resExpr };
        return resExpr;
    }

    private CatalogSchemaHelper GetSystemFunctionHelper(
        string fnName,
        Dictionary<string, object?> rawKwargs,
        CompileContext ctx)
    {
        CatalogSchemaHelper helper;
        if (ctx.Version == Version)
        {
            helper = Helpers.Values.First();
        }
        else if (!_systemFunctionHelpers.TryGetValue(ctx.Version, out helper!))
        {
            helper = new CatalogSchemaHelper(_catalogs[0], ctx.Version);
            _systemFunctionHelpers[ctx.Version] = helper;
        }

        if (!helper.SystemFunctions.ContainsKey(fnName))
        {
            var available = string.Join(", ", helper.SystemFunctions.Keys.OrderBy(k => k, StringComparer.Ordinal));
            throw new ExpressValidationError(
                $"Unknown system function '{fnName}' in A2UI {ctx.Version}. System functions: {(string.IsNullOrEmpty(available) ? "none" : available)}.");
        }
        if (rawKwargs.ContainsKey("catalogId"))
        {
            throw new ExpressValidationError(
                $"System function '{fnName}' is defined by the protocol, not a catalog, so it takes no catalogId.");
        }
        return helper;
    }

    private JsonObject CompileCallArgs(
        CatalogSchemaHelper helper,
        string fnName,
        List<object?> fnArgs,
        Dictionary<string, object?> rawKwargs,
        Dictionary<string, object?> rawSymbols,
        CompileContext ctx,
        bool isAction)
    {
        var fnProps = helper.GetFunctionProperties(fnName);
        var compiledArgs = new JsonObject();
        for (int idx = 0; idx < fnArgs.Count; idx++)
        {
            if (idx >= fnProps.Count)
                continue;
            var arg = fnArgs[idx];
            if (arg is SkippedNode)
                continue;
            var valItem = CompileValue(arg, rawSymbols, ctx, isAction);
            if (valItem is not null)
                compiledArgs[fnProps[idx]] = valItem;
        }

        foreach (var (k, v) in rawKwargs)
        {
            if (!fnProps.Contains(k, StringComparer.Ordinal))
                throw new ExpressInvalidParamError(fnName, k, fnProps);
            if (compiledArgs.ContainsKey(k))
                throw new ExpressDuplicateParamError(fnName, k);
            if (v is SkippedNode)
                continue;
            var valItem = CompileValue(v, rawSymbols, ctx, isAction);
            if (valItem is not null)
                compiledArgs[k] = valItem;
        }
        return compiledArgs;
    }

    internal JsonObject CompileExtensions(
        object? rawExt,
        Dictionary<string, object?> rawSymbols,
        string target,
        CompileContext ctx)
    {
        if (!ctx.AtLeastV10)
        {
            throw new ExpressValidationError(
                $"{target} sets extensions, which needs A2UI v1.0 or later (target version is {ctx.Version}).");
        }
        var top = ResolveAstVar(rawExt, rawSymbols, ctx, []);
        if (top is not Dictionary<string, object?>)
        {
            throw new ExpressValidationError(
                $"{target} extensions must be a map, got: {DescribeExpressValue(top)}");
        }
        CheckExtensionsAst(top, rawSymbols, target, ctx, []);
        var compiledExt = CompileValue(rawExt, rawSymbols, ctx) as JsonObject
                          ?? throw new ExpressValidationError($"{target} extensions must be a map.");
        return ValidateExtensions(compiledExt, target, ctx);
    }

    private static object? ResolveAstVar(
        object? node,
        Dictionary<string, object?> rawSymbols,
        CompileContext ctx,
        HashSet<string> seen)
    {
        var cur = node;
        while (cur is VariableNode varNode)
        {
            var name = varNode.Name;
            ctx.ReferencedVars.Add(name);
            if (!seen.Add(name))
                throw new ExpressValidationError($"Variable '{name}' refers to itself.");
            if (!rawSymbols.TryGetValue(name, out cur))
            {
                if (ctx.AllowPending)
                    throw new PendingVariableException(name);
                throw new ExpressValidationError($"Undefined variable '{name}' in {ctx.Version} expression.");
            }
        }
        return cur;
    }

    private void CheckExtensionsAst(
        object? node,
        Dictionary<string, object?> rawSymbols,
        string target,
        CompileContext ctx,
        HashSet<string> seen)
    {
        var localSeen = new HashSet<string>(seen, StringComparer.Ordinal);
        var resolved = ResolveAstVar(node, rawSymbols, ctx, localSeen);
        if (resolved is Dictionary<string, object?> dict)
        {
            foreach (var v in dict.Values)
                CheckExtensionsAst(v, rawSymbols, target, ctx, localSeen);
        }
        else if (resolved is List<object?> list)
        {
            foreach (var item in list)
                CheckExtensionsAst(item, rawSymbols, target, ctx, localSeen);
        }
        else if (resolved is CallNode call)
        {
            var catId = call.Kwargs.GetValueOrDefault("catalogId") as string;
            if (DefinesComponent(call.Name, catId))
                throw new ExpressValidationError($"{target} extensions cannot contain component '{call.Name}'.");
            if (call.Name is "Event" or "_template" or SurfaceStatement or DeleteSurfaceStatement && catId is null)
                throw new ExpressValidationError($"{target} extensions cannot contain '{call.Name}()'.");
            foreach (var arg in call.Args)
                CheckExtensionsAst(arg, rawSymbols, target, ctx, localSeen);
            foreach (var kwVal in call.Kwargs.Values)
                CheckExtensionsAst(kwVal, rawSymbols, target, ctx, localSeen);
        }
    }

    private static JsonObject ValidateExtensions(JsonObject ext, string target, CompileContext ctx)
    {
        if (!ctx.AtLeastV10)
        {
            throw new ExpressValidationError(
                $"{target} sets extensions, which needs A2UI v1.0 or later (target version is {ctx.Version}).");
        }
        foreach (var (k, _) in ext)
        {
            if (string.IsNullOrEmpty(k) || !Uax31.IsValidIdentifier(k))
                throw new ExpressValidationError($"{target} extension key '{k}' is not a valid UAX 31 identifier.");
        }
        return ext;
    }

    internal bool DefinesComponent(string name, string? catId)
    {
        if (catId is not null && Helpers.TryGetValue(catId, out var h))
            return h.Components.ContainsKey(name);
        return CatalogHelpers.CatalogsDefining(Helpers, "component", name).Count > 0;
    }

    private bool DefinesFunction(string name, string? catId)
    {
        if (name.StartsWith('@'))
            return true;
        if (catId is not null)
            return Helpers.TryGetValue(catId, out var h) && h.Functions.ContainsKey(name);
        return CatalogHelpers.CatalogsDefining(Helpers, "function", name).Count > 0;
    }

    private (CatalogSchemaHelper Helper, string? WriteCatalogId) Resolve(
        string kind,
        string name,
        string? explicitCatId,
        CompileContext ctx,
        string label,
        string kindLabel)
    {
        if (explicitCatId is not null)
        {
            if (!ctx.AtLeastV10)
            {
                throw new ExpressValidationError(
                    $"{label} sets catalogId, but A2UI {ctx.Version} only allows catalogId on the surface. Per-component and per-function catalogId overrides need A2UI v1.0 or later.");
            }
            if (!Helpers.TryGetValue(explicitCatId, out var helper))
            {
                var available = string.Join(", ", _catalogs.Select(c => c.CatalogId));
                throw new ExpressValidationError(
                    $"{label} specifies unknown catalogId '{explicitCatId}'. Loaded catalogs: {available}.");
            }
            bool defined = kind == "component"
                ? helper.Components.ContainsKey(name)
                : helper.Functions.ContainsKey(name);
            if (!defined)
            {
                throw new ExpressValidationError(
                    $"Unknown {kindLabel} '{name}' not defined in catalog '{explicitCatId}'.");
            }
            return (helper, explicitCatId);
        }

        var defining = new List<(string CatId, CatalogSchemaHelper Helper)>();
        foreach (var (catId, h) in Helpers)
        {
            bool has = kind == "component"
                ? h.Components.ContainsKey(name)
                : h.Functions.ContainsKey(name);
            if (has)
                defining.Add((catId, h));
        }

        if (defining.Count == 0)
        {
            if (kind == "component")
            {
                var allComps = Helpers.Values.SelectMany(h => h.Components.Keys).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal);
                throw new ExpressUnknownComponentError(name, allComps);
            }
            var allFns = Helpers.Values.SelectMany(h => h.Functions.Keys).Where(k => !k.StartsWith('@')).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal);
            throw new ExpressValidationError(
                $"Unknown {kindLabel} '{name}'. Available functions: {string.Join(", ", allFns)}");
        }

        if (defining.Count > 1)
        {
            var catIds = string.Join(", ", defining.Select(d => $"'{d.CatId}'"));
            throw new ExpressValidationError(
                $"Ambiguous {kindLabel} '{name}' is defined in multiple catalogs ({catIds}); specify catalogId= explicitly.");
        }

        var (matchedCatId, matchedHelper) = defining[0];
        var writeCatalogId = _catalogs.Count > 1 ? matchedCatId : null;
        return (matchedHelper, writeCatalogId);
    }

    internal static string ResolveComponentId(string fallbackId, CallNode node, bool atLeastV10)
    {
        if (!node.Kwargs.TryGetValue(IdKey, out var rawId))
            return fallbackId;
        if (rawId is not string idStr || string.IsNullOrEmpty(idStr))
            throw new ExpressValidationError($"Component id must be a non-empty string, got: {DescribeExpressValue(rawId)}");
        if (atLeastV10 && !Uax31.IsValidIdentifier(idStr))
            throw new ExpressValidationError($"Component id '{idStr}' is not a valid UAX 31 identifier.");
        return idStr;
    }

    private static bool IsCheckExpression(object? arg, out List<CheckNode> checks)
    {
        if (arg is CheckNode cn)
        {
            checks = [cn];
            return true;
        }
        if (arg is List<object?> list && list.Count > 0 && list.All(i => i is CheckNode))
        {
            checks = list.Cast<CheckNode>().ToList();
            return true;
        }
        checks = [];
        return false;
    }

    private static ValueSlot? PropertySlot(ValueSlot? slot, string key) =>
        slot?.Helper.ResolvePropertySchema(slot.Schema, key) is { } s
            ? new ValueSlot(s, slot.Helper)
            : null;

    private static ValueSlot? ItemSlot(ValueSlot? slot) =>
        slot?.Helper.ResolveItemSchema(slot.Schema) is { } s
            ? new ValueSlot(s, slot.Helper)
            : null;

    private static string? TryGetString(JsonNode? node) =>
        node is JsonValue jv && jv.TryGetValue<string>(out var s) ? s : null;

    private static bool IsObjectSchemaType(JsonNode? typeNode)
    {
        if (typeNode is null)
            return true;
        if (typeNode is JsonValue tv && tv.TryGetValue<string>(out var s))
            return s == "object";
        if (typeNode is JsonArray arr)
            return arr.Any(item => item is JsonValue iv && iv.TryGetValue<string>(out var itemType) && itemType == "object");
        return false;
    }

    private static string? SchemaRefType(JsonObject schema, HashSet<JsonObject>? visited = null)
    {
        visited ??= new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);
        if (!visited.Add(schema))
            return null;

        if (TryGetString(schema["$ref"]) is { } refVal)
        {
            if (refVal.Contains("ChildList", StringComparison.Ordinal))
                return "ChildList";
            if (refVal.Contains("Child", StringComparison.Ordinal) || refVal.Contains("ComponentId", StringComparison.Ordinal))
                return "Child";
            if (refVal.Contains("Action", StringComparison.Ordinal))
                return "Action";
        }
        if (CatalogSchemaHelper.IsFlattenedAction(schema))
            return "Action";
        foreach (var key in new[] { "oneOf", "anyOf", "allOf" })
        {
            if (schema[key] is JsonArray branches)
            {
                foreach (var sub in branches.OfType<JsonObject>())
                {
                    var res = SchemaRefType(sub, visited);
                    if (res is not null)
                        return res;
                }
            }
        }
        return null;
    }

    private static bool SchemaAllowsDatabinding(
        JsonObject? propSchema,
        string pathKey = "@path",
        HashSet<JsonObject>? visited = null)
    {
        if (propSchema is null)
            return false;
        visited ??= new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);
        if (!visited.Add(propSchema))
            return false;

        if (TryGetString(propSchema["$ref"]) is { } refVal &&
            (refVal.Contains("DataBinding", StringComparison.Ordinal) ||
             refVal.Contains("Dynamic", StringComparison.Ordinal)))
        {
            return true;
        }
        if (IsObjectSchemaType(propSchema["type"]) &&
            propSchema["properties"] is JsonObject props &&
            props.Count == 1 &&
            props.ContainsKey(pathKey) &&
            propSchema["required"] is JsonArray reqArr &&
            reqArr.Any(r => r is JsonValue rv && rv.TryGetValue<string>(out var rs) && rs == pathKey))
        {
            return true;
        }
        foreach (var key in new[] { "allOf", "oneOf", "anyOf" })
        {
            if (propSchema[key] is JsonArray arr)
            {
                foreach (var sub in arr.OfType<JsonObject>())
                {
                    if (SchemaAllowsDatabinding(sub, pathKey, visited))
                        return true;
                }
            }
        }
        return false;
    }

    private static bool AllowsDatabindingAtAst(
        object? node,
        JsonObject? schema,
        CatalogSchemaHelper compHelper,
        Dictionary<string, object?> rawSymbols,
        string pathKey,
        HashSet<string>? seen = null)
    {
        if (node is PathNode)
            return schema is null || SchemaAllowsDatabinding(schema, pathKey);

        if (node is VariableNode vn)
        {
            seen ??= new HashSet<string>(StringComparer.Ordinal);
            if (seen.Contains(vn.Name) || !rawSymbols.TryGetValue(vn.Name, out var target))
                return true;
            var nextSeen = new HashSet<string>(seen, StringComparer.Ordinal) { vn.Name };
            return AllowsDatabindingAtAst(target, schema, compHelper, rawSymbols, pathKey, nextSeen);
        }

        if (node is List<object?> list)
        {
            var itemSchema = schema is not null ? compHelper.ResolveItemSchema(schema) : null;
            return list.All(item => AllowsDatabindingAtAst(item, itemSchema, compHelper, rawSymbols, pathKey, seen));
        }

        if (node is Dictionary<string, object?> dict)
        {
            foreach (var (k, v) in dict)
            {
                var subSchema = schema is not null ? compHelper.ResolvePropertySchema(schema, k) : null;
                if (!AllowsDatabindingAtAst(v, subSchema, compHelper, rawSymbols, pathKey, seen))
                    return false;
            }
            return true;
        }

        return true;
    }

    private static bool SchemaHasLabelValue(JsonObject? schema, HashSet<JsonObject>? visited = null)
    {
        if (schema is null)
            return false;
        visited ??= new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);
        if (!visited.Add(schema))
            return false;

        if (schema["properties"] is JsonObject props &&
            props.ContainsKey("label") &&
            props.ContainsKey("value"))
        {
            return true;
        }

        foreach (var key in new[] { "allOf", "oneOf", "anyOf" })
        {
            if (schema[key] is JsonArray branches &&
                branches.OfType<JsonObject>().Any(sub => SchemaHasLabelValue(sub, visited)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool SchemaExpectsOptionObjects(JsonObject? propSchema, HashSet<JsonObject>? visited = null)
    {
        if (propSchema is null)
            return false;
        visited ??= new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);
        if (!visited.Add(propSchema))
            return false;

        if (propSchema["items"] is JsonObject itemsObj)
            return SchemaHasLabelValue(itemsObj);

        foreach (var key in new[] { "allOf", "oneOf", "anyOf" })
        {
            if (propSchema[key] is JsonArray branches &&
                branches.OfType<JsonObject>().Any(sub => SchemaExpectsOptionObjects(sub, visited)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasDatabinding(object? node, Dictionary<string, object?> rawSymbols, HashSet<string>? seen = null)
    {
        if (node is PathNode)
            return true;
        if (node is VariableNode vn)
        {
            seen ??= new HashSet<string>(StringComparer.Ordinal);
            if (!seen.Add(vn.Name))
                return false;
            return rawSymbols.TryGetValue(vn.Name, out var target) && HasDatabinding(target, rawSymbols, seen);
        }
        if (node is Dictionary<string, object?> dict)
            return dict.Values.Any(v => HasDatabinding(v, rawSymbols, seen));
        if (node is List<object?> list)
            return list.Any(item => HasDatabinding(item, rawSymbols, seen));
        return false;
    }

    private static bool ResolvesToPath(object? node, Dictionary<string, object?> rawSymbols)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var cur = node;
        while (cur is VariableNode vn)
        {
            if (!seen.Add(vn.Name) || !rawSymbols.TryGetValue(vn.Name, out cur))
                return false;
        }
        return cur is PathNode;
    }

    private static string? ExtractBindingPath(JsonNode? pathVal, string pathKey)
    {
        if (pathVal is JsonObject obj && obj.Count == 1 && obj[pathKey]?.GetValue<string>() is { } p)
            return p;
        return null;
    }

    private static string StripPathPrefix(string pathName)
    {
        if (pathName.StartsWith("$/", StringComparison.Ordinal))
            return pathName[2..];
        if (pathName.StartsWith('$') || pathName.StartsWith('/'))
            return pathName[1..];
        return pathName;
    }

    internal static string ToJsonPointer(string pathName) =>
        "/" + StripPathPrefix(pathName);

    private static int ParseArrayIndex(string segment, string pathName)
    {
        if (!ArrayIndexRegex().IsMatch(segment))
        {
            throw new ExpressValidationError(
                $"Cannot use non-numeric segment '{segment}' on an array in path '{pathName}'.");
        }
        if (!int.TryParse(segment, System.Globalization.CultureInfo.InvariantCulture, out int idx) || idx > MaxArrayIndex)
        {
            throw new ExpressValidationError(
                $"Cannot set path '{pathName}': array index '{segment}' exceeds maximum supported index ({MaxArrayIndex}).");
        }
        return idx;
    }

    private static JsonNode StepPathContainer(
        JsonNode current,
        string segment,
        string nextSegment,
        string pathName)
    {
        bool isNextIndex = ArrayIndexRegex().IsMatch(nextSegment);
        if (current is JsonObject obj)
        {
            var existing = obj[segment];
            if (existing is null)
            {
                JsonNode child = isNextIndex ? new JsonArray() : new JsonObject();
                obj[segment] = child;
                return child;
            }
            if (existing is JsonObject or JsonArray)
                return existing;
            throw new ExpressValidationError(
                $"Cannot set path '{pathName}': segment '{segment}' is a primitive value.");
        }

        if (current is JsonArray arr)
        {
            int idx = ParseArrayIndex(segment, pathName);
            while (arr.Count <= idx)
                arr.Add(null);
            var existing = arr[idx];
            if (existing is null)
            {
                JsonNode child = isNextIndex ? new JsonArray() : new JsonObject();
                arr[idx] = child;
                return child;
            }
            if (existing is JsonObject or JsonArray)
                return existing;
            throw new ExpressValidationError(
                $"Cannot set path '{pathName}': segment '{segment}' is a primitive value.");
        }

        throw new ExpressValidationError(
            $"Cannot set path '{pathName}': segment '{segment}' is a primitive value.");
    }

    internal static void SetNestedPath(JsonObject dataModel, string pathName, JsonNode? compiledVal)
    {
        var cleanPath = StripPathPrefix(pathName);
        if (string.IsNullOrEmpty(cleanPath))
        {
            if (compiledVal is not JsonObject rootObj)
            {
                throw new ExpressValidationError(
                    $"Cannot set root data model '{pathName}' to a non-map value.");
            }
            dataModel.Clear();
            foreach (var (k, v) in rootObj)
                dataModel[k] = v?.DeepClone();
            return;
        }

        var keys = cleanPath.Split('/');
        JsonNode current = dataModel;
        for (int i = 0; i < keys.Length - 1; i++)
            current = StepPathContainer(current, keys[i], keys[i + 1], pathName);

        var lastKey = keys[^1];
        if (current is JsonObject obj)
        {
            obj[lastKey] = compiledVal?.DeepClone();
            return;
        }
        if (current is JsonArray arr)
        {
            int idx = ParseArrayIndex(lastKey, pathName);
            while (arr.Count <= idx)
                arr.Add(null);
            arr[idx] = compiledVal?.DeepClone();
            return;
        }
        throw new ExpressValidationError(
            $"Cannot set path '{pathName}': segment '{lastKey}' target is not a container.");
    }

    private static string DescribeExpressValue(object? val) =>
        val switch
        {
            null => "null",
            bool b => b ? "true" : "false",
            string s => $"'{s}'",
            PathNode pn => $"${pn.Path}",
            CallNode cn => $"{cn.Name}(...)",
            CheckNode ch => $"?{ch.Name}(...)",
            VariableNode vn => vn.Name,
            List<object?> => "an array",
            Dictionary<string, object?> => "a map",
            _ => val.ToString() ?? "unknown"
        };

    internal static JsonObject ConvertMessageToV08(JsonObject msg)
    {
        if (msg["createSurface"] is JsonObject cs)
        {
            var br = new JsonObject
            {
                ["surfaceId"] = cs["surfaceId"]?.GetValue<string>() ?? "default",
                ["root"] = "root"
            };
            if (cs["catalogId"] is not null)
                br["catalogId"] = cs["catalogId"]!.DeepClone();
            return new JsonObject { ["beginRendering"] = br };
        }
        if (msg["updateComponents"] is JsonObject uc)
        {
            var v08Comps = new JsonArray();
            if (uc["components"] is JsonArray comps)
            {
                foreach (var c in comps.OfType<JsonObject>())
                    v08Comps.Add((JsonNode)ConvertComponentToV08(c));
            }
            return new JsonObject
            {
                ["surfaceUpdate"] = new JsonObject
                {
                    ["surfaceId"] = uc["surfaceId"]?.GetValue<string>() ?? "default",
                    ["components"] = v08Comps
                }
            };
        }
        if (msg["updateDataModel"] is JsonObject udm)
        {
            var dmu = new JsonObject
            {
                ["surfaceId"] = udm["surfaceId"]?.GetValue<string>() ?? "default",
                ["path"] = udm["path"]?.GetValue<string>() ?? "/",
                ["contents"] = ConvertValueToV08Contents(udm["value"] as JsonObject)
            };
            return new JsonObject { ["dataModelUpdate"] = dmu };
        }
        if (msg["deleteSurface"] is JsonObject ds)
        {
            return new JsonObject
            {
                ["deleteSurface"] = new JsonObject
                {
                    ["surfaceId"] = ds["surfaceId"]?.GetValue<string>() ?? "default"
                }
            };
        }
        return msg;
    }

    private static JsonObject ConvertComponentToV08(JsonObject comp)
    {
        var compId = comp["id"]?.GetValue<string>() ?? "";
        var compType = comp["component"]?.GetValue<string>() ?? "";
        var props = new JsonObject();
        foreach (var (k, v) in comp)
        {
            if (k is "id" or "component" or "weight") continue;
            props[k] = ConvertPropertyToV08(k, v);
        }
        var wrapper = new JsonObject
        {
            ["id"] = compId,
            ["component"] = new JsonObject { [compType] = props }
        };
        if (comp["weight"] is not null)
            wrapper["weight"] = comp["weight"]!.DeepClone();
        return wrapper;
    }

    private static JsonNode? ConvertPropertyToV08(string propName, JsonNode? val)
    {
        if (propName == "children")
        {
            if (val is JsonArray arr)
                return new JsonObject { ["explicitList"] = arr.DeepClone() };
            if (val is JsonObject tmpl && tmpl.ContainsKey("path") && tmpl.ContainsKey("componentId"))
            {
                return new JsonObject
                {
                    ["template"] = new JsonObject
                    {
                        ["dataBinding"] = tmpl["path"]?.DeepClone(),
                        ["componentId"] = tmpl["componentId"]?.DeepClone()
                    }
                };
            }
        }
        if (propName == "action" && val is JsonObject actObj && actObj["event"] is JsonObject evtObj)
        {
            var v08Act = new JsonObject { ["name"] = evtObj["name"]?.DeepClone() };
            if (evtObj["context"] is JsonObject ctxObj)
            {
                var ctxList = new JsonArray();
                foreach (var (ck, cv) in ctxObj)
                {
                    ctxList.Add((JsonNode)new JsonObject
                    {
                        ["key"] = ck,
                        ["value"] = ConvertDynamicValueToV08(cv)
                    });
                }
                v08Act["context"] = ctxList;
            }
            return v08Act;
        }
        if (propName is "child" or "variant" or "usageHint" or "distribution" or "alignment" or "fit")
            return val?.DeepClone();

        return ConvertDynamicValueToV08(val);
    }

    private static JsonNode? ConvertDynamicValueToV08(JsonNode? val)
    {
        if (val is JsonValue jv)
        {
            if (jv.TryGetValue<string>(out var s))
                return new JsonObject { ["literalString"] = s };
            if (jv.TryGetValue<bool>(out var b))
                return new JsonObject { ["literalBoolean"] = b };
            if (jv.TryGetValue<long>(out var l))
                return new JsonObject { ["literalNumber"] = l };
            if (jv.TryGetValue<double>(out var d))
                return new JsonObject { ["literalNumber"] = d };
        }
        return val?.DeepClone();
    }

    private static JsonArray ConvertValueToV08Contents(JsonObject? obj)
    {
        var arr = new JsonArray();
        if (obj is null) return arr;
        foreach (var (k, v) in obj)
        {
            var entry = new JsonObject { ["key"] = k };
            if (v is JsonValue jv)
            {
                if (jv.TryGetValue<string>(out var s)) entry["valueString"] = s;
                else if (jv.TryGetValue<bool>(out var b)) entry["valueBoolean"] = b;
                else if (jv.TryGetValue<long>(out var l)) entry["valueNumber"] = l;
                else if (jv.TryGetValue<double>(out var d)) entry["valueNumber"] = d;
            }
            else if (v is JsonObject subObj)
            {
                entry["valueMap"] = ConvertValueToV08Contents(subObj);
            }
            arr.Add((JsonNode)entry);
        }
        return arr;
    }
}
