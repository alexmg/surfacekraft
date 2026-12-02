
namespace A2ui.Hosting.AgUi;

/// <summary>
/// Options controlling the <c>POST /api/express</c> decompilation endpoint.
/// </summary>
public sealed class A2uiExpressEndpointOptions
{
    public int MaxBodyBytes { get; set; } = 512 * 1024;
    public int MaxComponents { get; set; } = 200;
}
