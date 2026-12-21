using System.Text.Json;
using System.Text.Json.Nodes;
using Surfacekraft.A2ui.AgentSdk.BasicCatalog;
using Surfacekraft.A2ui.AgentSdk.Builder;
using Surfacekraft.A2ui.AgentSdk.Builder.V10;
using Surfacekraft.A2ui.AgentSdk.Core;
using Surfacekraft.A2ui.AgentSdk.Exceptions;
using static Surfacekraft.A2ui.AgentSdk.Builder.V10.ComponentBuilderNodeExtensions;

var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
var catalog = BasicCatalog.GetCatalog(A2uiVersion.V10);

// 1. Author a nested v1.0 component tree using strongly-typed C# builders.
var root = new Card(
    new Column(
    [
        new Text(
            "Profile Settings",
            variant: TextVariant.Body,
            accessibility: new AccessibilityAttributes(label: "Profile Settings Heading")),

        new Text(new FormatString("Signed in as ${/user/email}")),

        new TextField(
            label: "Display Name",
            value: new DataBinding("/user/displayName"),
            checks:
            [
                new CheckRule(
                    new Required(new DataBinding("/user/displayName")),
                    "Display name is required."),
            ]),

        new ChoicePicker(
            options:
            [
                new ChoicePickerOption("Light", "light"),
                new ChoicePickerOption("Dark", "dark"),
            ],
            value: new DataBinding("/prefs/theme"),
            label: "Theme",
            variant: ChoicePickerVariant.MutuallyExclusive),

        new Button(
            child: new Text("Save Changes"),
            action: A2uiAction.FromEvent(new ActionEvent(
                "save_settings",
                context: new Dictionary<string, DynamicValue>
                {
                    ["displayName"] = new DataBinding("/user/displayName"),
                    ["theme"] = new DataBinding("/prefs/theme"),
                },
                userMessage: "Saving profile settings")),
            variant: ButtonVariant.Primary),
    ]),
    id: "root")
    .WithExtension("analytics_section", "settings");

// 2. Flatten the tree into A2UI wire component JsonObjects.
List<JsonObject> flatComponents = ComponentTreeFlattener.Flatten(root);

var createMessage = new CreateSurfaceMessage(
    new CreateSurface(
        surfaceId: "settings-card",
        catalogId: BasicCatalogV10.CatalogId)).ToJsonObject();

var updateComponentsMessage = new UpdateComponentsMessage(
    new UpdateComponents(
        surfaceId: "settings-card",
        components: flatComponents)).ToJsonObject();

var updateDataModelMessage = new UpdateDataModelMessage(
    new UpdateDataModel(
        surfaceId: "settings-card",
        path: "/",
        value: new JsonObject
        {
            ["user"] = new JsonObject
            {
                ["email"] = "alex@example.com",
                ["displayName"] = "Alex",
            },
            ["prefs"] = new JsonObject
            {
                ["theme"] = new JsonArray("dark"),
            },
        })).ToJsonObject();

// 3. Validate the complete message sequence against the v1.0 Basic Catalog schema.
var messages = new JsonArray(
    createMessage.DeepClone(),
    updateComponentsMessage.DeepClone(),
    updateDataModelMessage.DeepClone());

catalog.Validator.Validate(messages);
Console.WriteLine($"Validated {messages.Count} message(s) ({flatComponents.Count} flattened components).");
Console.WriteLine(messages.ToJsonString(jsonOptions));

// 4. Round-trip the flattened root component back into a strongly-typed C# node.
JsonObject rootJson = flatComponents.Single(c => c["id"]?.GetValue<string>() == "root");
var roundTripped = (Card)BasicCatalogV10.FromJson(rootJson);
var childId = roundTripped.Child is ComponentRef childRef ? childRef.Id : roundTripped.Child.Id;
Console.WriteLine($"\nRound-tripped component: {roundTripped.GetType().Name} (id='{roundTripped.Id}', child='{childId}')");

// 5. Demonstrate A2uiValidationError when deserializing a component missing a required field.
Console.WriteLine("\n=== Validation Error Example ===");
var missingRequiredField = new JsonObject
{
    ["id"] = "broken-card",
    ["component"] = "Card",
};

try
{
    BasicCatalogV10.FromJson(missingRequiredField);
}
catch (A2uiValidationError ex)
{
    Console.WriteLine($"Caught {nameof(A2uiValidationError)} [{ex.Code}] at '{ex.Path}': {ex.Message}");
}
