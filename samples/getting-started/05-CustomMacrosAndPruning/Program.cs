using System.ClientModel;
using CustomMacrosAndPruning;
using Microsoft.Extensions.AI;
using OpenAI;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.CatalogTransformers;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;
using Surfacekraft.A2ui.AgentSdk.Transformers.Macros;
using Surfacekraft.A2ui.Extensions.AI;

var endpoint = Environment.GetEnvironmentVariable("OPENAI_ENDPOINT");
var model = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-6-luna";
var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");

// 1. Prune the Basic Catalog to only the components our KPI dashboard needs.
A2uiCatalog fullCatalog = BasicCatalog.GetCatalog(A2uiVersion.V10);
var pruner = new ComponentPruningTransformer(["Card", "Column", "Row", "Text", "Button", "Divider"]);
A2uiCatalog prunedCatalog = pruner.Transform(fullCatalog);

// 2. Register MetricCardMacro and synthesize an inference catalog that includes it.
var expander = new MacroExpander(
    macros: [MetricCardMacro.Create()],
    baseCatalogs: [prunedCatalog],
    protocolVersion: "1.0");

A2uiCatalog inferenceCatalog = expander.TransformToInferenceCatalog(prunedCatalog);

Console.WriteLine($"Full catalog: {fullCatalog.Components.Count} components");
Console.WriteLine($"Pruned catalog: {prunedCatalog.Components.Count} components ({string.Join(", ", prunedCatalog.Components.Keys)})");
Console.WriteLine($"Inference catalog (with macro): {inferenceCatalog.Components.Count} components ({string.Join(", ", inferenceCatalog.Components.Keys)})\n");

if (string.IsNullOrWhiteSpace(apiKey) && string.IsNullOrWhiteSpace(endpoint))
{
    Console.WriteLine("""
        No LLM credentials configured. Set OPENAI_API_KEY (or OPENAI_ENDPOINT for Ollama) to stream live macro expansion:

          OpenAI:
            $env:OPENAI_API_KEY = "sk-..."
            dotnet run --project samples/getting-started/05-CustomMacrosAndPruning/05-CustomMacrosAndPruning.csproj

          Ollama:
            $env:OPENAI_ENDPOINT = "http://localhost:11434/v1"
            $env:OPENAI_MODEL = "qwen3.5:9b"
            dotnet run --project samples/getting-started/05-CustomMacrosAndPruning/05-CustomMacrosAndPruning.csproj
        """);
    return;
}

IChatClient innerClient = string.IsNullOrWhiteSpace(endpoint)
    ? new OpenAIClient(apiKey!).GetChatClient(model).AsIChatClient()
    : new OpenAIClient(new ApiKeyCredential(apiKey ?? "ollama"), new OpenAIClientOptions { Endpoint = new Uri(endpoint) })
        .GetChatClient(model).AsIChatClient();

var generator = new A2uiGenerator([new CatalogConfig(inferenceCatalog)]);

IChatClient chatClient = innerClient
    .AsBuilder()
    .UseA2ui(new A2uiChatClientOptions
    {
        Generator = generator,
        MacroExpander = expander,
        DefaultFormat = A2uiInferenceFormat.Express,
        EmitRawTextDeltas = true,
        MaxCompileRetries = 1,
        EnableExpressToDirectJsonFallback = true,
    })
    .Build();

var messages = new List<ChatMessage>
{
    new(ChatRole.System, "You are a SaaS analytics assistant. Prefer MetricCard for KPI tiles."),
    new(ChatRole.User, "Build a row of 3 KPI tiles: MRR ($42,800, +12% MoM), Churn (1.8%), and Active Users (3,410)."),
};

Console.WriteLine($"Streaming from model '{model}'...\n");
Console.WriteLine("--- Raw Model Output ---");

var expandedMessages = new List<System.Text.Json.Nodes.JsonObject>();

await foreach (ChatResponseUpdate update in chatClient.GetStreamingResponseAsync(messages))
{
    foreach (AIContent item in update.Contents)
    {
        switch (item)
        {
            case A2uiRawDeltaContent raw:
                Console.Write(raw.Delta);
                break;

            case A2uiMessagesContent ui:
                expandedMessages.AddRange(ui.Messages);
                break;

            case A2uiResultContent final:
                Console.WriteLine($"\n\n--- Expanded Basic Catalog Messages ({expandedMessages.Count}) ---");
                foreach (var expanded in expandedMessages)
                {
                    Console.WriteLine(expanded.ToJsonString());
                }
                Console.WriteLine($"\n[Result] succeeded={final.Result.Succeeded}, format={final.Result.Format}, totalMs={final.Result.TotalMs}");
                break;
        }
    }
}
