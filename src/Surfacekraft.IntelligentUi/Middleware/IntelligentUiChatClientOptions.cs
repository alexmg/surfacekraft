using Microsoft.Extensions.Logging;
using Surfacekraft.Abstractions;

namespace Surfacekraft.IntelligentUi;

/// <summary>
/// Configuration options for <see cref="IntelligentUiChatClient"/> (<c>UseIntelligentUi</c>).
/// </summary>
public sealed class IntelligentUiChatClientOptions
{
    /// <summary>When <see langword="true"/>, injects the canonical <see cref="IntelligentUiToolDeclaration"/> into <see cref="Microsoft.Extensions.AI.ChatOptions.Tools"/> when not already present. Defaults to <see langword="true"/>.</summary>
    public bool InjectToolDeclaration { get; set; } = true;

    /// <summary>When <see langword="true"/>, runs <see cref="IntelligentUiValidator"/> on completed payloads and emits <see cref="IntelligentUiValidationContent"/>. Defaults to <see langword="true"/>.</summary>
    public bool ValidateOutput { get; set; } = true;

    /// <summary>
    /// Maximum number of retry attempts when a buffered <c>generateSandboxedUi</c> call fails static validation
    /// with one or more <see cref="IntelligentUiValidationSeverity.Error"/> findings. Defaults to <c>0</c>.
    /// </summary>
    public int MaxValidationRetries { get; set; }

    /// <summary>
    /// Optional extractor factories used to stream live <c>generateSandboxedUi</c> tool-call argument deltas
    /// from provider-specific <see cref="Microsoft.Extensions.AI.ChatResponseUpdate.RawRepresentation"/>.
    /// Defaults to <see cref="OpenAiToolArgsDeltaExtractor"/> plus <see cref="JsonElementToolArgsDeltaExtractor"/>.
    /// </summary>
    public IList<IToolArgsDeltaExtractorFactory> ExtractorFactories { get; } =
    [
        new DelegateToolArgsDeltaExtractorFactory(static () => new OpenAiToolArgsDeltaExtractor()),
    ];

    /// <summary>When <see langword="true"/>, automatically appends <see cref="JsonElementToolArgsDeltaExtractor"/> after custom extractors. Defaults to <see langword="true"/>.</summary>
    public bool IncludeJsonElementExtractor { get; set; } = true;

    /// <summary>Optional <see cref="ILoggerFactory"/> for diagnostic logging.</summary>
    public ILoggerFactory? LoggerFactory { get; set; }

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegative(MaxValidationRetries);
    }

    internal IntelligentUiChatClientOptions Clone()
    {
        var copy = new IntelligentUiChatClientOptions
        {
            InjectToolDeclaration = InjectToolDeclaration,
            ValidateOutput = ValidateOutput,
            MaxValidationRetries = MaxValidationRetries,
            IncludeJsonElementExtractor = IncludeJsonElementExtractor,
            LoggerFactory = LoggerFactory,
        };
        copy.ExtractorFactories.Clear();
        foreach (var factory in ExtractorFactories)
        {
            copy.ExtractorFactories.Add(factory);
        }

        return copy;
    }
}
