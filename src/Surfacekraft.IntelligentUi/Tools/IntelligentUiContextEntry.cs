namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Transport-neutral application context entry forwarded into Intelligent UI system instructions
/// (for example, host design guidelines or available sandbox function descriptions).
/// </summary>
/// <param name="Description">Optional section title or descriptor for the context entry.</param>
/// <param name="Value">Context content text.</param>
public sealed record IntelligentUiContextEntry(string? Description, string? Value);
