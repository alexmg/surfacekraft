using Microsoft.Extensions.Logging;

namespace Surfacekraft.A2ui.AgentSdk.Diagnostics;

internal static partial class A2uiLogMessages
{
    [LoggerMessage(
        EventId = 1001,
        Level = LogLevel.Information,
        Message = "Loaded A2UI catalog {CatalogId} (v{Version}): {ComponentCount} components, {FunctionCount} functions ({TransformerCount} transformer(s), raw={RawComponentCount})")]
    public static partial void CatalogLoaded(
        ILogger logger,
        string catalogId,
        string version,
        int componentCount,
        int functionCount,
        int transformerCount,
        int rawComponentCount);

    [LoggerMessage(
        EventId = 1002,
        Level = LogLevel.Information,
        Message = "Created A2UI request processor: format={Format}, v{Version}, catalog={CatalogId} ({CatalogCount} active catalog(s))")]
    public static partial void ProcessorCreated(
        ILogger logger,
        string format,
        string version,
        string catalogId,
        int catalogCount);

    [LoggerMessage(
        EventId = 1003,
        Level = LogLevel.Debug,
        Message = "Generated A2UI {Format} prompt snippet (v{Version}, catalog={CatalogId}): {PromptChars} chars")]
    public static partial void PromptSnippetGenerated(
        ILogger logger,
        string format,
        string version,
        string catalogId,
        int promptChars);

    [LoggerMessage(
        EventId = 1004,
        Level = LogLevel.Debug,
        Message = "Parsed A2UI {Format} response (v{Version}): {BlockCount} block(s), {MessageCount} message(s) in {ElapsedMs:F1} ms")]
    public static partial void ParseCompleted(
        ILogger logger,
        string format,
        string version,
        int blockCount,
        int messageCount,
        double elapsedMs);

    [LoggerMessage(
        EventId = 1005,
        Level = LogLevel.Warning,
        Message = "Failed to parse A2UI {Format} response (v{Version}, code={ErrorCode}) in {ElapsedMs:F1} ms: {ErrorMessage}")]
    public static partial void ParseFailed(
        ILogger logger,
        string format,
        string version,
        string errorCode,
        double elapsedMs,
        string errorMessage);

    [LoggerMessage(
        EventId = 1006,
        Level = LogLevel.Debug,
        Message = "Opened A2UI {Format} response stream (v{Version}, wrapped={Wrapped}, afterRejectedBlock={AfterRejectedBlock})")]
    public static partial void StreamOpened(
        ILogger logger,
        string format,
        string version,
        bool wrapped,
        string afterRejectedBlock);

    [LoggerMessage(
        EventId = 1007,
        Level = LogLevel.Warning,
        Message = "Rejected A2UI {Format} stream block (v{Version}, code={ErrorCode}, afterRejectedBlock={AfterRejectedBlock}): {ErrorMessage}")]
    public static partial void StreamRejectedBlock(
        ILogger logger,
        string format,
        string version,
        string errorCode,
        string afterRejectedBlock,
        string errorMessage);

    [LoggerMessage(
        EventId = 1008,
        Level = LogLevel.Debug,
        Message = "Closed A2UI {Format} response stream (v{Version}): {ChunkCount} chunk(s), {MessageCount} message(s), {RejectedBlocks} rejected block(s) in {ElapsedMs:F1} ms")]
    public static partial void StreamClosed(
        ILogger logger,
        string format,
        string version,
        int chunkCount,
        int messageCount,
        int rejectedBlocks,
        double elapsedMs);

    [LoggerMessage(
        EventId = 1009,
        Level = LogLevel.Debug,
        Message = "Decompiled {InputMessages} A2UI v{Version} message(s) to Express ({OutputChars} chars) in {ElapsedMs:F1} ms")]
    public static partial void DecompileCompleted(
        ILogger logger,
        string version,
        int inputMessages,
        int outputChars,
        double elapsedMs);

    [LoggerMessage(
        EventId = 1010,
        Level = LogLevel.Warning,
        Message = "Failed to decompile A2UI v{Version} message(s) to Express (code={ErrorCode}) in {ElapsedMs:F1} ms: {ErrorMessage}")]
    public static partial void DecompileFailed(
        ILogger logger,
        string version,
        string errorCode,
        double elapsedMs,
        string errorMessage);

    [LoggerMessage(
        EventId = 1011,
        Level = LogLevel.Debug,
        Message = "Expanded A2UI macro {MacroName} (id={InstanceId}) into {ExpandedCount} component(s)")]
    public static partial void MacroExpanded(
        ILogger logger,
        string macroName,
        string? instanceId,
        int expandedCount);

    [LoggerMessage(
        EventId = 1012,
        Level = LogLevel.Warning,
        Message = "Failed to expand A2UI macro {MacroName} (id={InstanceId}, policy={Policy}): {ErrorMessage}")]
    public static partial void MacroExpansionFailed(
        ILogger logger,
        string macroName,
        string? instanceId,
        string policy,
        string errorMessage);
}
