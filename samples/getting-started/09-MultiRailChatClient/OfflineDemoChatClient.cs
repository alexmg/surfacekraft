using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Surfacekraft.Abstractions;
using Surfacekraft.IntelligentUi;

namespace MultiRailChatClient;

internal sealed class OfflineDemoChatClient(OfflineDemoChatClient.DemoRail rail) : IChatClient
{
    internal enum DemoRail
    {
        A2ui,
        IntelligentUi,
        McpApp,
    }

    public ChatClientMetadata Metadata { get; } = new("offline-demo");

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.Yield();
        switch (rail)
        {
            case DemoRail.A2ui:
                yield return new ChatResponseUpdate(
                    ChatRole.Assistant,
                    """
                    <a2ui>
                    surface("welcome")
                    root = Card(
                      Column([
                        Text("Welcome to Surfacekraft"),
                        Text("Running pure MEAI middleware without ASP.NET Core.", variant="caption")
                      ])
                    )
                    </a2ui>
                    """);
                break;

            case DemoRail.IntelligentUi:
                yield return new ChatResponseUpdate(ChatRole.Assistant,
                [
                    new ToolArgsDeltaContent(
                        "call-demo-1",
                        IntelligentUiConstants.ToolName,
                        """{"title":"Quick Counter","initialHeight":240,"css":".box{padding:12px}","html":"<div class='box'>0</div>"}""",
                        isCompleted: true),
                ]);
                break;

            case DemoRail.McpApp:
                if (messages.Any(static m => m.Role == ChatRole.Tool))
                {
                    yield return new ChatResponseUpdate(ChatRole.Assistant, "Opened the interactive status app.");
                    yield break;
                }

                yield return new ChatResponseUpdate(ChatRole.Assistant,
                [
                    new ToolArgsDeltaContent("call-mcp-1", "open_status_app", """{"env":"prod"}""", isCompleted: true),
                    new FunctionCallContent("call-mcp-1", "open_status_app", new Dictionary<string, object?> { ["env"] = "prod" }),
                ]);
                break;
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}
