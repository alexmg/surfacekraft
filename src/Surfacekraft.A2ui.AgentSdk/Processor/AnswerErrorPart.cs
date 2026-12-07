using Surfacekraft.A2ui.AgentSdk.Exceptions;

namespace Surfacekraft.A2ui.AgentSdk.Processor;

/// <summary>
/// A non-fatal A2UI error emitted when a block in the streamed answer was rejected.
/// </summary>
public sealed record AnswerErrorPart(A2uiError Error) : AnswerPart;
