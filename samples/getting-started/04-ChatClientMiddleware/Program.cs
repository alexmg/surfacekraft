using System.ClientModel;
using Microsoft.Extensions.AI;
using OpenAI;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.Extensions.AI;

var endpoint = Environment.GetEnvironmentVariable("OPENAI_ENDPOINT");
var model = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-6-luna";
var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");

if (string.IsNullOrWhiteSpace(apiKey) && string.IsNullOrWhiteSpace(endpoint))
{
    Console.WriteLine("""
        No LLM credentials configured. Set OPENAI_API_KEY (or OPENAI_ENDPOINT for a local server):

          OpenAI:
            $env:OPENAI_API_KEY = "sk-..."
            dotnet run --project samples/getting-started/04-ChatClientMiddleware/04-ChatClientMiddleware.csproj

          Ollama (local, no API key required):
            $env:OPENAI_ENDPOINT = "http://localhost:11434/v1"
            $env:OPENAI_MODEL = "qwen3.5:9b"
            dotnet run --project samples/getting-started/04-ChatClientMiddleware/04-ChatClientMiddleware.csproj
        """);
    return;
}

IChatClient innerClient = string.IsNullOrWhiteSpace(endpoint)
    ? new OpenAIClient(apiKey!).GetChatClient(model).AsIChatClient()
    : new OpenAIClient(new ApiKeyCredential(apiKey ?? "ollama"), new OpenAIClientOptions { Endpoint = new Uri(endpoint) })
        .GetChatClient(model).AsIChatClient();

var generator = new A2uiGenerator([BasicCatalog.GetConfig(A2uiVersion.V10)]);

IChatClient chatClient = innerClient
    .AsBuilder()
    .UseA2ui(new A2uiChatClientOptions
    {
        Generator = generator,
        DefaultFormat = A2uiInferenceFormat.Express,
        MaxCompileRetries = 1,
        EnableExpressToDirectJsonFallback = true,
    })
    .Build();

var messages = new List<ChatMessage>
{
    new(ChatRole.System, "You are a concise personal finance assistant."),
    new(ChatRole.User, "Create a monthly budget breakdown card with housing, food, and savings."),
};

Console.WriteLine($"Streaming from model '{model}'...\n");

await foreach (ChatResponseUpdate update in chatClient.GetStreamingResponseAsync(messages))
{
    foreach (AIContent item in update.Contents)
    {
        switch (item)
        {
            case TextContent text:
                Console.Write(text.Text);
                break;

            case A2uiLifecycleContent lifecycle:
                var detail = lifecycle.ErrorMessage is null ? string.Empty : $" — {lifecycle.ErrorMessage}";
                Console.WriteLine($"\n[Lifecycle] {lifecycle.Stage} (format={lifecycle.Format}, attempt={lifecycle.Attempt}, fallback={lifecycle.IsFallback}){detail}");
                break;

            case A2uiMessagesContent ui:
                Console.WriteLine($"\n[A2UI] +{ui.Messages.Count} message(s) on '{ui.SurfaceId}':");
                foreach (var message in ui.Messages)
                {
                    Console.WriteLine($"  {message.ToJsonString()}");
                }
                break;

            case A2uiResultContent final:
                var r = final.Result;
                Console.WriteLine($"\n[Result] succeeded={r.Succeeded}, surface='{r.SurfaceId}', format={r.Format}, attempts={r.Attempts}, fallback={r.UsedFallback}, totalMs={r.TotalMs}");
                if (!r.Succeeded && !string.IsNullOrWhiteSpace(r.ErrorMessage))
                {
                    Console.WriteLine($"[Error] {r.ErrorMessage}");
                }
                break;
        }
    }
}
