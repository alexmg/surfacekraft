using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using AGUI.Abstractions;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace A2uiPlayground.Sample;

/// <summary>
/// Builds AG-UI <see cref="ActivitySnapshotEvent"/>, <see cref="ActivityDeltaEvent"/>, and
/// <see cref="CustomEvent"/> frames wrapped as <see cref="AgentResponseUpdate"/> for pass-through
/// by <c>MapAGUIServer</c>.
/// </summary>
public static class A2uiSurfaceEmitter
{
    public const string A2uiVersion = "1.0";
    public const string GenerativeUiActivityType = "generative-ui-surface";
    public const string GenerativeUiChatTarget = "chat";
    public const string PipelineEventName = "a2ui.pipeline";

    public static string SurfaceMessageId(string surfaceId) => $"genui:{surfaceId}";

    public static AgentResponseUpdate Pipeline(Stopwatch stopwatch, string stage, JsonObject? detail = null)
    {
        var payload = detail is not null ? (JsonObject)detail.DeepClone() : new JsonObject();
        payload["stage"] = stage;
        payload["t"] = stopwatch.ElapsedMilliseconds;

        var customEvent = new CustomEvent
        {
            Name = PipelineEventName,
            Value = ToJsonElement(payload),
        };

        return WrapEvent(customEvent);
    }

    public static AgentResponseUpdate CreateSurface(
        string surfaceId,
        string catalogId,
        IReadOnlyList<JsonObject>? components = null,
        JsonObject? dataModel = null)
    {
        var createPayload = new JsonObject
        {
            ["surfaceId"] = surfaceId,
            ["catalogId"] = catalogId,
        };

        if (components is { Count: > 0 })
        {
            createPayload["components"] = CloneArray(components);
        }

        if (dataModel is { Count: > 0 })
        {
            createPayload["dataModel"] = dataModel.DeepClone();
        }

        var createOp = new JsonObject
        {
            ["version"] = A2uiVersion,
            ["createSurface"] = createPayload,
        };

        var content = new JsonObject
        {
            ["surfaceId"] = surfaceId,
            ["target"] = GenerativeUiChatTarget,
            ["catalogId"] = catalogId,
            ["operations"] = new JsonArray(createOp),
            ["status"] = "streaming",
            ["rejected"] = new JsonArray(),
        };

        var snapshot = new ActivitySnapshotEvent
        {
            MessageId = SurfaceMessageId(surfaceId),
            ActivityType = GenerativeUiActivityType,
            Content = ToJsonElement(content),
            Replace = true,
        };

        return WrapEvent(snapshot);
    }

    public static AgentResponseUpdate ReopenSurface(string surfaceId)
    {
        var patch = new JsonArray
        {
            new JsonObject { ["op"] = "replace", ["path"] = "/status", ["value"] = "streaming" },
            new JsonObject { ["op"] = "replace", ["path"] = "/rejected", ["value"] = new JsonArray() },
        };

        return ActivityDelta(surfaceId, patch);
    }

    public static AgentResponseUpdate UpsertComponents(string surfaceId, IReadOnlyList<JsonObject> components)
    {
        var operation = new JsonObject
        {
            ["version"] = A2uiVersion,
            ["updateComponents"] = new JsonObject
            {
                ["surfaceId"] = surfaceId,
                ["components"] = CloneArray(components),
            },
        };

        var patch = new JsonArray
        {
            new JsonObject
            {
                ["op"] = "add",
                ["path"] = "/operations/-",
                ["value"] = operation,
            },
        };

        return ActivityDelta(surfaceId, patch);
    }

    public static AgentResponseUpdate UpdateDataModel(string surfaceId, JsonObject dataModel, string path = "/")
    {
        var operation = new JsonObject
        {
            ["version"] = A2uiVersion,
            ["updateDataModel"] = new JsonObject
            {
                ["surfaceId"] = surfaceId,
                ["path"] = path,
                ["value"] = dataModel.DeepClone(),
            },
        };

        var patch = new JsonArray
        {
            new JsonObject
            {
                ["op"] = "add",
                ["path"] = "/operations/-",
                ["value"] = operation,
            },
        };

        return ActivityDelta(surfaceId, patch);
    }

    public static AgentResponseUpdate CloseSurface(string surfaceId)
    {
        var patch = new JsonArray
        {
            new JsonObject { ["op"] = "replace", ["path"] = "/status", ["value"] = "ready" },
        };

        return ActivityDelta(surfaceId, patch);
    }

    public static AgentResponseUpdate Text(string text) =>
        new(new ChatResponseUpdate(ChatRole.Assistant, text));

    private static AgentResponseUpdate ActivityDelta(string surfaceId, JsonArray patch)
    {
        var delta = new ActivityDeltaEvent
        {
            MessageId = SurfaceMessageId(surfaceId),
            ActivityType = GenerativeUiActivityType,
            Patch = ToJsonElement(patch),
        };

        return WrapEvent(delta);
    }

    private static AgentResponseUpdate WrapEvent(BaseEvent aguiEvent) =>
        new(new ChatResponseUpdate
        {
            Role = ChatRole.Assistant,
            RawRepresentation = aguiEvent,
        });

    private static JsonArray CloneArray(IReadOnlyList<JsonObject> items)
    {
        var arr = new JsonArray();
        foreach (var item in items)
        {
            arr.Add(item.DeepClone());
        }

        return arr;
    }

    private static JsonElement ToJsonElement(JsonNode node)
    {
        using var doc = JsonDocument.Parse(node.ToJsonString());
        return doc.RootElement.Clone();
    }
}
