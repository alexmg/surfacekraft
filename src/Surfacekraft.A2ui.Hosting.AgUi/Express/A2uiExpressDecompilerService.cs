using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Microsoft.Extensions.Logging;

namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Combines <see cref="ExpressIdentifierNormalizer"/> and <see cref="ExpressDecompiler"/>
/// for a configured <see cref="A2uiCatalog"/>.
/// </summary>
public sealed class A2uiExpressDecompilerService
{
    private readonly ExpressDecompiler _decompiler;

    /// <summary>Initializes a new <see cref="A2uiExpressDecompilerService"/> for <paramref name="catalog"/>.</summary>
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

    /// <summary>Gets the <see cref="A2uiCatalog"/> used for identifier normalization and decompilation.</summary>
    public A2uiCatalog Catalog { get; }

    /// <summary>Gets the target A2UI protocol version string passed to the decompiler.</summary>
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
