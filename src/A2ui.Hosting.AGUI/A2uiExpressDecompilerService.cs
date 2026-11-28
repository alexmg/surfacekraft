using System.Text.Json.Nodes;
using A2ui.AgentSdk.InferenceFormats.Express;
using A2ui.AgentSdk.Schema;
using Microsoft.Extensions.Logging;

namespace A2ui.Hosting.AGUI;

/// <summary>
/// Result of normalizing component IDs and decompiling A2UI JSON operations to Express DSL.
/// </summary>
public sealed record ExpressDecompileResult(string Express, int Renamed);

/// <summary>
/// Combines <see cref="ExpressIdentifierNormalizer"/> and <see cref="ExpressDecompiler"/>
/// for a configured <see cref="A2uiCatalog"/>.
/// </summary>
public sealed class A2uiExpressDecompilerService
{
    private readonly ExpressDecompiler _decompiler;

    public A2uiExpressDecompilerService(
        A2uiCatalog catalog,
        string protocolVersion = A2uiSurfaceEmitter.A2uiVersion,
        ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentException.ThrowIfNullOrWhiteSpace(protocolVersion);

        Catalog = catalog;
        ProtocolVersion = protocolVersion;
        _decompiler = new ExpressDecompiler([catalog], protocolVersion, loggerFactory: loggerFactory);
    }

    public A2uiCatalog Catalog { get; }
    public string ProtocolVersion { get; }

    /// <summary>
    /// Decompiles <paramref name="operations"/> directly without renaming component identifiers.
    /// </summary>
    public string DecompileRaw(IEnumerable<JsonObject> operations, bool includeTags = false)
    {
        ArgumentNullException.ThrowIfNull(operations);
        return _decompiler.Decompile(operations, includeTags: includeTags);
    }

    /// <summary>
    /// Normalizes non-identifier component IDs and references, then decompiles to Express DSL.
    /// </summary>
    public ExpressDecompileResult Decompile(IReadOnlyList<JsonObject> operations, bool includeTags = false)
    {
        ArgumentNullException.ThrowIfNull(operations);
        var (normalizedOps, renamed) = ExpressIdentifierNormalizer.NormalizeIds(Catalog, operations);
        var express = _decompiler.Decompile(normalizedOps, includeTags: includeTags);
        return new ExpressDecompileResult(express, renamed);
    }
}
