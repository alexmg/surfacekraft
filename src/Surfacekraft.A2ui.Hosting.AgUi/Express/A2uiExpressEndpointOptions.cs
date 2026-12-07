
namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Options controlling the <c>POST /api/express</c> decompilation endpoint.
/// </summary>
public sealed class A2uiExpressEndpointOptions
{
    /// <summary>Gets or sets the maximum accepted request body size in bytes (default 512 KiB).</summary>
    public int MaxBodyBytes { get; set; } = 512 * 1024;

    /// <summary>Gets or sets the maximum total component count accepted per decompilation request (default 200).</summary>
    public int MaxComponents { get; set; } = 200;
}
