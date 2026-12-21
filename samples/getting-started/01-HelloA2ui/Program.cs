using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Parser;
using Surfacekraft.A2ui.AgentSdk.Processor;
using Surfacekraft.A2ui.AgentSdk.Schema;

// 1. Register the bundled A2UI v1.0 Basic Catalog once at startup.
CatalogConfig basicCatalog = BasicCatalog.GetConfig(A2uiVersion.V10);
var generator = new A2uiGenerator([basicCatalog]);

// 2. Negotiate capabilities for an incoming client request.
var rendererCapabilities = new JsonObject
{
    ["1.0"] = new JsonObject
    {
        ["supportedCatalogIds"] = new JsonArray(basicCatalog.Catalog.CatalogId),
    },
};

A2uiRequestProcessor processor = generator.CreateProcessor(rendererCapabilities);
var jsonOptions = new JsonSerializerOptions { WriteIndented = true };

string simulatedModelReply = """
    Here is your trip summary:
    <a2ui>
    surface("trip-summary")
    $/trip/destination = "Kyoto, Japan"
    $/trip/dates = "Oct 12 – Oct 19"

    root = Card(
      Column([
        Text($/trip/destination),
        Text($/trip/dates, variant="caption"),
        Divider(),
        Button(Text("Confirm itinerary"), action=Event("confirm_trip"))
      ])
    )
    </a2ui>
    Let me know if you want to adjust your dates!
    """;

// 3. Parse a complete response in one shot.
Console.WriteLine("=== ParseResponse (complete reply) ===");
foreach (ResponsePart part in processor.ParseResponse(simulatedModelReply))
{
    switch (part)
    {
        case TextPart text when !string.IsNullOrWhiteSpace(text.Text):
            Console.WriteLine($"[Text] {text.Text.Trim()}");
            break;

        case A2uiPart ui:
            Console.WriteLine($"[A2UI] {ui.A2ui.Count} message(s):");
            foreach (JsonObject message in ui.A2ui)
            {
                Console.WriteLine(message.ToJsonString(jsonOptions));
            }
            break;
    }
}

// 4. Feed the exact same reply incrementally through OpenStream().
Console.WriteLine();
Console.WriteLine("=== OpenStream (chunked reply) ===");
var stream = processor.OpenStream();
const int chunkSize = 48;
var streamedMessageCount = 0;

for (var i = 0; i < simulatedModelReply.Length; i += chunkSize)
{
    var chunk = simulatedModelReply.Substring(i, Math.Min(chunkSize, simulatedModelReply.Length - i));
    foreach (StreamPart part in stream.Append(chunk))
    {
        PrintStreamPart(part, ref streamedMessageCount);
    }
}

foreach (StreamPart part in stream.FinalizeStream())
{
    PrintStreamPart(part, ref streamedMessageCount);
}

Console.WriteLine($"\nStreamed {streamedMessageCount} compiled A2UI message(s) incrementally.");

static void PrintStreamPart(StreamPart part, ref int messageCount)
{
    switch (part)
    {
        case TextPart text when !string.IsNullOrWhiteSpace(text.Text):
            Console.WriteLine($"[Stream Text] {text.Text.Trim()}");
            break;

        case A2uiPart ui:
            messageCount += ui.A2ui.Count;
            var opNames = string.Join(", ", ui.A2ui.Select(m => m.Select(kv => kv.Key).FirstOrDefault(k => k != "version") ?? "unknown"));
            Console.WriteLine($"[Stream A2UI] +{ui.A2ui.Count} message(s) ({opNames})");
            break;
    }
}
