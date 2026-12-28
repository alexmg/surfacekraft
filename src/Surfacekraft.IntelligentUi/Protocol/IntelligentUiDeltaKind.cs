namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Kind of incremental state mutation emitted by <see cref="IntelligentUiArgsParser"/> while streaming
/// <c>generateSandboxedUi</c> tool arguments.
/// </summary>
public enum IntelligentUiDeltaKind
{
    /// <summary>Initializes the widget snapshot with optional <c>initialHeight</c> and <c>generating</c> state.</summary>
    Snapshot = 0,

    /// <summary>Adds or sets a top-level widget property (for example, <c>css</c>, <c>cssComplete</c>, <c>html</c>, <c>jsFunctions</c>).</summary>
    AddProperty = 1,

    /// <summary>Appends a string chunk or item to a top-level array property (<c>html</c>, <c>placeholderMessages</c>, or <c>jsExpressions</c>).</summary>
    AppendArrayItem = 2,

    /// <summary>Marks widget generation complete (<c>generating = false</c>).</summary>
    Complete = 3,
}
