
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

internal sealed class SurfaceScope
{
    public string SurfaceId { get; }
    public bool HasSurfaceDirective { get; }
    public bool? SendDataModel { get; }
    public bool IsUpdate { get; }
    public object? Extensions { get; }
    public Dictionary<string, object?> RawSymbols { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, object?> DataPathAssignments { get; } = new(StringComparer.Ordinal);

    public SurfaceScope(
        string surfaceId,
        bool hasSurfaceDirective = false,
        bool? sendDataModel = null,
        bool isUpdate = false,
        object? extensions = null)
    {
        SurfaceId = surfaceId;
        HasSurfaceDirective = hasSurfaceDirective;
        SendDataModel = sendDataModel;
        IsUpdate = isUpdate;
        Extensions = extensions;
    }
}
