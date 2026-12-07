
namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.DirectJson;

internal sealed class PartialReadCache
{
    public DirectJsonReadState Plain { get; } = new();
    public DirectJsonReadState Straight { get; } = new();
    public bool Complete { get; set; }
}
