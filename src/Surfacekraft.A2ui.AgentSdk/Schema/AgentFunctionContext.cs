
namespace Surfacekraft.A2ui.AgentSdk.Schema;

/// <summary>
/// Contextual metadata passed to an <see cref="AgentFunction"/> invocation.
/// </summary>
/// <param name="CatalogId">Identifier of the catalog declaring the function.</param>
/// <param name="SurfaceId">Identifier of the surface originating the call.</param>
/// <param name="FunctionCallId">Unique call identifier for correlation.</param>
public sealed record AgentFunctionContext(
    string CatalogId,
    string SurfaceId,
    string FunctionCallId);
