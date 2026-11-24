using System.ClientModel;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using A2UI.AgentSdk.A2A;
using A2UI.AgentSdk.AgentFramework;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Parser;
using A2UI.AgentSdk.Schema;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;
using BundledBasicCatalog = A2UI.AgentSdk.BasicCatalog.BasicCatalog;

var endpoint = Environment.GetEnvironmentVariable("OPENAI_ENDPOINT")
    ?? throw new InvalidOperationException("OPENAI_ENDPOINT is not set.");
var model = Environment.GetEnvironmentVariable("OPENAI_MODEL")
    ?? throw new InvalidOperationException("OPENAI_MODEL is not set.");
var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")
    ?? throw new InvalidOperationException("OPENAI_API_KEY is not set.");

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

const string roleDescription =
    "You are a helpful restaurant finding assistant. Your final output MUST include A2UI UI JSON.";
const string uiDescription =
    """
    - If the query is for a list of restaurants, call get_restaurants and use that tool output as data.
    - Use updateDataModel with path "/items" when populating items.
    - Use booking-style responses only when the user asks to reserve.
    """;

var instruction = new A2uiAgentBuilder()
    .WithA2uiVersion(A2uiVersion.V09)
    .WithCatalog(BundledBasicCatalog.GetConfig(
        A2uiVersion.V09,
        examplesPath: Path.Combine(AppContext.BaseDirectory, "examples", "0.9")))
    .WithSchemaModifier(SchemaModifiers.RemoveStrictValidation)
    .WithRoleDescription(roleDescription)
    .WithUiDescription(uiDescription)
    .WithIncludeSchema()
    .WithIncludeExamples()
    .BuildSystemPrompt();

var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(endpoint) };
var openAIClient = new OpenAIClient(new ApiKeyCredential(apiKey), clientOptions);
IChatClient chatClient = openAIClient
    .GetChatClient(model)
    .AsIChatClient()
    .AsBuilder()
    .UseOpenTelemetry()
    .Build();

AIAgent agent = new ChatClientAgent(
    chatClient,
    instructions: instruction,
    name: "RestaurantFinderAgent",
    tools: [AIFunctionFactory.Create(GetRestaurants)]);

// In-memory session store keyed by contextId for multi-turn conversation.
var sessions = new ConcurrentDictionary<string, Task<AgentSession>>();

var app = builder.Build();
app.UseCors();
app.UseStaticFiles();
app.MapDefaultEndpoints();

app.MapPost("/chat", async (HttpRequest httpReq, CancellationToken ct) =>
{
    ChatRequest? req = null;
    try
    {
        req = await httpReq.ReadFromJsonAsync<ChatRequest>(ct);
    }
    catch (Exception ex)
    {
        return Results.BadRequest($"Invalid JSON body: {ex.Message}");
    }

    if (req is null) return Results.BadRequest("Empty request body.");

    var contextId = req.ContextId ?? Guid.NewGuid().ToString("N");
    AgentSession session = await sessions.GetOrAdd(
        contextId,
        async _ => await agent.CreateSessionAsync());

    string userText;
    if (req.Event is not null)
    {
        userText = $"[UI Event]: {JsonSerializer.Serialize(req.Event)}";
    }
    else if (!string.IsNullOrWhiteSpace(req.Query))
    {
        userText = req.Query;
    }
    else
    {
        return Results.BadRequest("Request must include either 'query' or 'event'.");
    }

    AgentResponse response;
    try
    {
        response = await agent.RunAsync(userText, session, null, ct);
    }
    catch (Exception ex)
    {
        return Results.Problem(detail: ex.Message, statusCode: 500);
    }

    var responseText = response.Text;
    var parts = new List<object>();

    try
    {
        var responseParts = A2uiResponseParser.ParseResponseToParts(responseText);
        foreach (var part in responseParts)
        {
            if (!string.IsNullOrWhiteSpace(part.Text))
            {
                parts.Add(new { kind = "text", text = part.Text });
            }

            if (part.A2uiJson is not null)
            {
                parts.Add(new
                {
                    kind = "data",
                    data = part.A2uiJson,
                    metadata = new { mimeType = A2uiA2a.A2uiMimeType },
                });
            }
        }
    }
    catch (InvalidOperationException)
    {
        // No A2UI tags — return the full response as a plain text part.
        parts.Add(new { kind = "text", text = responseText });
    }

    return Results.Json(new { parts, contextId });
});

app.Run();

[Description("Get a list of restaurants filtered by cuisine and location.")]
static string GetRestaurants(
    [Description("Cuisine preference, e.g. Italian, Chinese.")] string? cuisine,
    [Description("Location preference, e.g. New York.")] string? location,
    [Description("Maximum number of restaurants to return.")] int count = 5)
{
    var dataPath = Path.Combine(AppContext.BaseDirectory, "restaurant_data.json");
    if (!File.Exists(dataPath))
    {
        Console.WriteLine($"Data file not found at '{dataPath}'. Returning empty list.");
        return "[]";
    }

    var json = File.ReadAllText(dataPath);
    var restaurants = JsonSerializer.Deserialize<List<Restaurant>>(json) ?? [];

    var filtered = restaurants
        .Where(r =>
            (string.IsNullOrWhiteSpace(cuisine) ||
             r.Name.Contains(cuisine, StringComparison.OrdinalIgnoreCase) ||
             r.Detail.Contains(cuisine, StringComparison.OrdinalIgnoreCase)) &&
            (string.IsNullOrWhiteSpace(location) ||
             r.Address.Contains(location, StringComparison.OrdinalIgnoreCase)))
        .Take(Math.Max(1, count))
        .ToList();

    return JsonSerializer.Serialize(filtered);
}

file sealed record ChatRequest(
    [property: JsonPropertyName("query")] string? Query,
    [property: JsonPropertyName("event")] JsonObject? Event,
    [property: JsonPropertyName("contextId")] string? ContextId);

file sealed record Restaurant(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("detail")] string Detail,
    [property: JsonPropertyName("imageUrl")] string ImageUrl,
    [property: JsonPropertyName("rating")] string Rating,
    [property: JsonPropertyName("infoLink")] string InfoLink,
    [property: JsonPropertyName("address")] string Address);
