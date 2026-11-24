using A2UI.AgentSdk.A2A;
using A2UI.AgentSdk.AgentFramework;
using A2UI.AgentSdk.Core;
using A2UI.AgentSdk.Parser;
using A2UI.AgentSdk.Schema;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;
using System.ClientModel;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using BundledBasicCatalog = A2UI.AgentSdk.BasicCatalog.BasicCatalog;

var endpoint = Environment.GetEnvironmentVariable("OPENAI_ENDPOINT")
    ?? throw new InvalidOperationException("OPENAI_ENDPOINT is not set.");
var model = Environment.GetEnvironmentVariable("OPENAI_MODEL")
    ?? throw new InvalidOperationException("OPENAI_MODEL is not set.");
var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")
    ?? throw new InvalidOperationException("OPENAI_API_KEY is not set.");

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

// Ensure we listen on port 5001
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(5001);
});

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

const string roleDescription =
    "You are a helpful travel assistant. You help users search flights and hotels, and guide them through passenger registration. Your final output MUST include A2UI UI JSON.";

const string uiDescription =
    """
    - If the user wants to search for flights or hotels, call get_flights_and_hotels and return a flight-results or hotel-results card.
    - Wrap all A2UI payloads inside <a2ui-json>...</a2ui-json> tags.
    - Show lists using Columns, Rows, and Text components with data model bindings.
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

var agent = new ChatClientAgent(
    chatClient,
    instructions: instruction,
    name: "TravelAgent",
    tools: [AIFunctionFactory.Create(GetFlightsAndHotels)]);

// Store sessions for multi-turn conversations
var sessions = new ConcurrentDictionary<string, Task<AgentSession>>();
// Store flight selections in memory per contextId
var selectedFlights = new ConcurrentDictionary<string, Flight>();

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

    var parts = new List<object>();

    // 1. Programmatic interception of structured A2UI UI events
    if (req.Event is not null)
    {
        var eventName = req.Event["name"]?.ToString();
        var context = req.Event["context"] as JsonObject;

        Console.WriteLine($"[C# Agent] Handling UI Event '{eventName}' for context {contextId}");

        if (eventName == "search_flights" && context is not null)
        {
            var origin = context["origin"]?.ToString();
            var destination = context["destination"]?.ToString();
            
            var flightResults = QueryFlights(origin, destination);

            // Construct surface layout definition and load data model
            var uiPayload = CreateFlightResultsPayload(flightResults);
            parts.Add(new { kind = "text", text = $"Here are the available flights from {origin} to {destination}:" });
            parts.Add(new
            {
                kind = "data",
                data = uiPayload,
                metadata = new { mimeType = A2uiA2a.A2uiMimeType }
            });

            return Results.Json(new { parts, contextId });
        }
        else if (eventName == "select_flight" && context is not null)
        {
            var flightId = context["flightId"]?.ToString() ?? "";
            var airline = context["airline"]?.ToString() ?? "";
            var priceVal = context["price"]?.ToString() ?? "0";
            decimal.TryParse(priceVal, out var price);

            var flight = new Flight(flightId, airline, "", "", price, "", 0, "", "");
            selectedFlights[contextId] = flight;

            // Generate the passenger form
            var formPayload = CreatePassengerFormPayload(flight);
            parts.Add(new { kind = "text", text = $"Great selection! Please provide your passenger details for {airline} (Flight {flightId}) costing ${price}." });
            parts.Add(new
            {
                kind = "data",
                data = formPayload,
                metadata = new { mimeType = A2uiA2a.A2uiMimeType }
            });

            return Results.Json(new { parts, contextId });
        }
        else if (eventName == "submit_passenger_info" && context is not null)
        {
            var fullName = context["fullName"]?.ToString()?.Trim() ?? "";
            var email = context["email"]?.ToString()?.Trim() ?? "";
            var passport = context["passportNumber"]?.ToString()?.Trim() ?? "";

            selectedFlights.TryGetValue(contextId, out var flight);
            var flightSummary = flight != null ? $"{flight.Airline} (Flight {flight.Id}) - ${flight.Price}" : "Selected Flight";

            // Programmatic Server-Side Form Validation in C#
            if (string.IsNullOrWhiteSpace(fullName) || fullName.Length < 3)
            {
                var validationPayload = CreatePassengerFormPayload(flight, "Please enter a valid full name as shown in your passport.");
                parts.Add(new { kind = "text", text = "There was a validation error. Please check the form." });
                parts.Add(new { kind = "data", data = validationPayload, metadata = new { mimeType = A2uiA2a.A2uiMimeType } });
                return Results.Json(new { parts, contextId });
            }

            if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            {
                var validationPayload = CreatePassengerFormPayload(flight, "A valid email address is required for sending your ticket.");
                parts.Add(new { kind = "text", text = "There was a validation error. Please check the form." });
                parts.Add(new { kind = "data", data = validationPayload, metadata = new { mimeType = A2uiA2a.A2uiMimeType } });
                return Results.Json(new { parts, contextId });
            }

            if (string.IsNullOrWhiteSpace(passport) || passport.Length < 6)
            {
                var validationPayload = CreatePassengerFormPayload(flight, "Passport number must be at least 6 characters long.");
                parts.Add(new { kind = "text", text = "There was a validation error. Please check the form." });
                parts.Add(new { kind = "data", data = validationPayload, metadata = new { mimeType = A2uiA2a.A2uiMimeType } });
                return Results.Json(new { parts, contextId });
            }

            // Registration Successful - Return Confirmation Card
            var confirmationPayload = CreateConfirmationPayload(flight, fullName, email, passport);
            parts.Add(new { kind = "text", text = $"Congratulations {fullName}! Your booking has been confirmed. Confirmation Number: CONF-{Random.Shared.Next(100000, 999999)}" });
            parts.Add(new
            {
                kind = "data",
                data = confirmationPayload,
                metadata = new { mimeType = A2uiA2a.A2uiMimeType }
            });

            return Results.Json(new { parts, contextId });
        }
    }

    // 2. Fallback to LLM Chat Agent for general natural language processing
    string userText = !string.IsNullOrWhiteSpace(req.Query) ? req.Query : "Hello";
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
        parts.Add(new { kind = "text", text = responseText });
    }

    return Results.Json(new { parts, contextId });
});

app.Run();

[Description("Get a list of flights or hotels matching query constraints.")]
static string GetFlightsAndHotels(
    [Description("Type of query, either 'flights' or 'hotels'.")] string type,
    [Description("Origin location (for flights).")] string? origin,
    [Description("Destination location (for flights or hotels).")] string? destination)
{
    var dataPath = Path.Combine(AppContext.BaseDirectory, "travel_data.json");
    if (!File.Exists(dataPath)) return "{}";

    var json = File.ReadAllText(dataPath);
    var data = JsonSerializer.Deserialize<TravelData>(json, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    if (data is null) return "{}";

    if (type.Equals("flights", StringComparison.OrdinalIgnoreCase))
    {
        var filtered = data.Flights
            .Where(f => (string.IsNullOrEmpty(origin) || f.Origin.Contains(origin, StringComparison.OrdinalIgnoreCase)) &&
                        (string.IsNullOrEmpty(destination) || f.Destination.Contains(destination, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        return JsonSerializer.Serialize(filtered);
    }
    else
    {
        var filtered = data.Hotels
            .Where(h => string.IsNullOrEmpty(destination) || h.Location.Contains(destination, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return JsonSerializer.Serialize(filtered);
    }
}

static List<Flight> QueryFlights(string? origin, string? destination)
{
    var dataPath = Path.Combine(AppContext.BaseDirectory, "travel_data.json");
    if (!File.Exists(dataPath)) return [];

    var json = File.ReadAllText(dataPath);
    var data = JsonSerializer.Deserialize<TravelData>(json, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    if (data is null) return [];

    return data.Flights
        .Where(f => (string.IsNullOrEmpty(origin) || f.Origin.Contains(origin, StringComparison.OrdinalIgnoreCase)) &&
                    (string.IsNullOrEmpty(destination) || f.Destination.Contains(destination, StringComparison.OrdinalIgnoreCase)))
        .ToList();
}

static JsonArray CreateFlightResultsPayload(List<Flight> flights)
{
    var flightsArray = new JsonArray();
    foreach (var f in flights)
    {
        flightsArray.Add(new JsonObject
        {
            ["id"] = f.Id,
            ["airline"] = f.Airline,
            ["price"] = f.Price,
            ["departureTime"] = $"{f.DepartureTime} - {f.ArrivalTime} (Stops: {f.Stops})"
        });
    }

    return new JsonArray
    {
        new JsonObject
        {
            ["version"] = "v0.9",
            ["createSurface"] = new JsonObject
            {
                ["surfaceId"] = "flight-results",
                ["catalogId"] = "https://a2ui.org/specification/v0_9/basic_catalog.json"
            }
        },
        new JsonObject
        {
            ["version"] = "v0.9",
            ["updateComponents"] = new JsonObject
            {
                ["surfaceId"] = "flight-results",
                ["components"] = new JsonArray
                {
                    new JsonObject { ["id"] = "root", ["component"] = "Card", ["child"] = "results-column" },
                    new JsonObject { ["id"] = "results-column", ["component"] = "Column", ["children"] = new JsonArray { "results-header", "flights-list" } },
                    new JsonObject { ["id"] = "results-header", ["component"] = "Text", ["variant"] = "h3", ["text"] = "Select Your Flight" },
                    new JsonObject
                    {
                        ["id"] = "flights-list",
                        ["component"] = "Column",
                        ["children"] = new JsonObject { ["path"] = "/flights", ["componentId"] = "flight-row-template" }
                    },
                    new JsonObject
                    {
                        ["id"] = "flight-row-template",
                        ["component"] = "Row",
                        ["children"] = new JsonArray { "flight-details", "flight-price-action" },
                        ["justify"] = "spaceBetween",
                        ["align"] = "center"
                    },
                    new JsonObject { ["id"] = "flight-details", ["component"] = "Column", ["children"] = new JsonArray { "airline-name", "route-times" } },
                    new JsonObject { ["id"] = "airline-name", ["component"] = "Text", ["variant"] = "body", ["text"] = new JsonObject { ["path"] = "airline" } },
                    new JsonObject { ["id"] = "route-times", ["component"] = "Text", ["variant"] = "caption", ["text"] = new JsonObject { ["path"] = "departureTime" } },
                    new JsonObject { ["id"] = "flight-price-action", ["component"] = "Row", ["children"] = new JsonArray { "flight-price", "select-btn" }, ["align"] = "center" },
                    new JsonObject
                    {
                        ["id"] = "flight-price",
                        ["component"] = "Text",
                        ["variant"] = "body",
                        ["text"] = new JsonObject
                        {
                            ["call"] = "formatCurrency",
                            ["args"] = new JsonObject { ["value"] = new JsonObject { ["path"] = "price" }, ["currency"] = "USD" },
                            ["returnType"] = "string"
                        }
                    },
                    new JsonObject
                    {
                        ["id"] = "select-btn",
                        ["component"] = "Button",
                        ["child"] = "select-btn-text",
                        ["action"] = new JsonObject
                        {
                            ["event"] = new JsonObject
                            {
                                ["name"] = "select_flight",
                                ["context"] = new JsonObject
                                {
                                    ["flightId"] = new JsonObject { ["path"] = "id" },
                                    ["airline"] = new JsonObject { ["path"] = "airline" },
                                    ["price"] = new JsonObject { ["path"] = "price" }
                                }
                            }
                        }
                    },
                    new JsonObject { ["id"] = "select-btn-text", ["component"] = "Text", ["text"] = "Select" }
                }
            }
        },
        new JsonObject
        {
            ["version"] = "v0.9",
            ["updateDataModel"] = new JsonObject
            {
                ["surfaceId"] = "flight-results",
                ["value"] = new JsonObject { ["flights"] = flightsArray }
            }
        }
    };
}

static JsonArray CreatePassengerFormPayload(Flight? flight, string validationError = "")
{
    var flightSummary = flight != null ? $"{flight.Airline} (Flight {flight.Id}) - ${flight.Price}" : "Selected Flight";

    return new JsonArray
    {
        new JsonObject
        {
            ["version"] = "v0.9",
            ["createSurface"] = new JsonObject
            {
                ["surfaceId"] = "passenger-form",
                ["catalogId"] = "https://a2ui.org/specification/v0_9/basic_catalog.json"
            }
        },
        new JsonObject
        {
            ["version"] = "v0.9",
            ["updateComponents"] = new JsonObject
            {
                ["surfaceId"] = "passenger-form",
                ["components"] = new JsonArray
                {
                    new JsonObject { ["id"] = "root", ["component"] = "Card", ["child"] = "form-column" },
                    new JsonObject
                    {
                        ["id"] = "form-column",
                        ["component"] = "Column",
                        ["children"] = new JsonArray { "form-title", "selected-flight-summary", "name-field", "email-field", "passport-field", "error-message", "book-button" }
                    },
                    new JsonObject { ["id"] = "form-title", ["component"] = "Text", ["variant"] = "h3", ["text"] = "Passenger Information" },
                    new JsonObject { ["id"] = "selected-flight-summary", ["component"] = "Text", ["variant"] = "caption", ["text"] = new JsonObject { ["path"] = "/flightSummary" } },
                    new JsonObject { ["id"] = "name-field", ["component"] = "TextField", ["label"] = "Full Name (as in Passport)", ["value"] = new JsonObject { ["path"] = "/fullName" } },
                    new JsonObject { ["id"] = "email-field", ["component"] = "TextField", ["label"] = "Email Address", ["value"] = new JsonObject { ["path"] = "/email" } },
                    new JsonObject { ["id"] = "passport-field", ["component"] = "TextField", ["label"] = "Passport Number", ["value"] = new JsonObject { ["path"] = "/passportNumber" } },
                    new JsonObject { ["id"] = "error-message", ["component"] = "Text", ["variant"] = "caption", ["text"] = new JsonObject { ["path"] = "/validationError" } },
                    new JsonObject
                    {
                        ["id"] = "book-button",
                        ["component"] = "Button",
                        ["child"] = "book-button-text",
                        ["action"] = new JsonObject
                        {
                            ["event"] = new JsonObject
                            {
                                ["name"] = "submit_passenger_info",
                                ["context"] = new JsonObject
                                {
                                    ["fullName"] = new JsonObject { ["path"] = "/fullName" },
                                    ["email"] = new JsonObject { ["path"] = "/email" },
                                    ["passportNumber"] = new JsonObject { ["path"] = "/passportNumber" }
                                }
                            }
                        }
                    },
                    new JsonObject { ["id"] = "book-button-text", ["component"] = "Text", ["text"] = "Confirm & Book Ticket" }
                }
            }
        },
        new JsonObject
        {
            ["version"] = "v0.9",
            ["updateDataModel"] = new JsonObject
            {
                ["surfaceId"] = "passenger-form",
                ["value"] = new JsonObject
                {
                    ["flightSummary"] = flightSummary,
                    ["fullName"] = "",
                    ["email"] = "",
                    ["passportNumber"] = "",
                    ["validationError"] = validationError
                }
            }
        }
    };
}

static JsonArray CreateConfirmationPayload(Flight? flight, string fullName, string email, string passport)
{
    var flightInfo = flight != null ? $"{flight.Airline} (Flight {flight.Id})" : "Your Flight";
    var confirmationCode = $"CONF-{Random.Shared.Next(100000, 999999)}";

    return new JsonArray
    {
        new JsonObject
        {
            ["version"] = "v0.9",
            ["createSurface"] = new JsonObject
            {
                ["surfaceId"] = "booking-confirmation",
                ["catalogId"] = "https://a2ui.org/specification/v0_9/basic_catalog.json"
            }
        },
        new JsonObject
        {
            ["version"] = "v0.9",
            ["updateComponents"] = new JsonObject
            {
                ["surfaceId"] = "booking-confirmation",
                ["components"] = new JsonArray
                {
                    new JsonObject { ["id"] = "root", ["component"] = "Card", ["child"] = "confirm-column" },
                    new JsonObject
                    {
                        ["id"] = "confirm-column",
                        ["component"] = "Column",
                        ["children"] = new JsonArray { "confirm-title", "success-icon", "confirm-number", "passenger-name", "flight-summary-text", "send-info" }
                    },
                    new JsonObject { ["id"] = "confirm-title", ["component"] = "Text", ["variant"] = "h2", ["text"] = "Booking Confirmed!" },
                    new JsonObject { ["id"] = "success-icon", ["component"] = "Icon", ["name"] = "check_circle" },
                    new JsonObject { ["id"] = "confirm-number", ["component"] = "Text", ["variant"] = "h4", ["text"] = new JsonObject { ["path"] = "/confirmationNumber" } },
                    new JsonObject { ["id"] = "passenger-name", ["component"] = "Text", ["variant"] = "body", ["text"] = new JsonObject { ["path"] = "/passenger" } },
                    new JsonObject { ["id"] = "flight-summary-text", ["component"] = "Text", ["variant"] = "body", ["text"] = new JsonObject { ["path"] = "/flight" } },
                    new JsonObject { ["id"] = "send-info", ["component"] = "Text", ["variant"] = "caption", ["text"] = new JsonObject { ["path"] = "/notificationText" } }
                }
            }
        },
        new JsonObject
        {
            ["version"] = "v0.9",
            ["updateDataModel"] = new JsonObject
            {
                ["surfaceId"] = "booking-confirmation",
                ["value"] = new JsonObject
                {
                    ["confirmationNumber"] = $"Reference: {confirmationCode}",
                    ["passenger"] = $"Passenger: {fullName} (Passport: {passport})",
                    ["flight"] = $"Flight: {flightInfo}",
                    ["notificationText"] = $"E-ticket and receipt have been dispatched to: {email}"
                }
            }
        }
    };
}

file sealed record ChatRequest(
    [property: JsonPropertyName("query")] string? Query,
    [property: JsonPropertyName("event")] JsonObject? Event,
    [property: JsonPropertyName("contextId")] string? ContextId);

file sealed record Flight(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("airline")] string Airline,
    [property: JsonPropertyName("origin")] string Origin,
    [property: JsonPropertyName("destination")] string Destination,
    [property: JsonPropertyName("price")] decimal Price,
    [property: JsonPropertyName("duration")] string Duration,
    [property: JsonPropertyName("stops")] int Stops,
    [property: JsonPropertyName("departureTime")] string DepartureTime,
    [property: JsonPropertyName("arrivalTime")] string ArrivalTime);

file sealed record Hotel(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("location")] string Location,
    [property: JsonPropertyName("rating")] string Rating,
    [property: JsonPropertyName("pricePerNight")] decimal PricePerNight,
    [property: JsonPropertyName("imageUrl")] string ImageUrl);

file sealed record TravelData(
    [property: JsonPropertyName("flights")] List<Flight> Flights,
    [property: JsonPropertyName("hotels")] List<Hotel> Hotels);
