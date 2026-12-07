using Surfacekraft.A2ui.AgentSdk.Utils;

namespace Surfacekraft.A2ui.AgentSdk.Processor;

/// <summary>
/// A surface the streamed answer created, in the order the model wrote it.
/// </summary>
public sealed record AnswerSurfacePart(SurfaceState Surface) : AnswerPart;
