using System.Text.Json;
using System.Text.Json.Nodes;
using AGUI.Abstractions;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace A2UI.Hosting.AGUI;

/// <summary>
/// Builds AG-UI <see cref="ActivitySnapshotEvent"/>, <see cref="ActivityDeltaEvent"/>, and
/// <see cref="AGUI.Abstractions.CustomEvent"/> frames wrapped as <see cref="AgentResponseUpdate"/>
/// for pass-through by <c>MapAGUIServer</c>.
/// </summary>
public static class A2uiSurfaceEmitter
{
    public const string A2uiVersion = A2uiSurfaceEnvelopeOptions.DefaultProtocolVersion;

    public static AgentResponseUpdate CustomEvent(string name, JsonObject payload)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(payload);

        var customEvent = new CustomEvent
        {
            Name = name,
            Value = ToJsonElement(payload),
        };

        return WrapEvent(customEvent);
    }

    public static AgentResponseUpdate CreateSurface(
        string surfaceId,
        string catalogId,
        IReadOnlyList<JsonObject>? components = null,
        JsonObject? dataModel = null,
        A2uiSurfaceEnvelopeOptions? envelope = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogId);

        var effective = envelope ?? A2uiSurfaceEnvelopeOptions.Default;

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
            ["version"] = effective.ProtocolVersion,
            ["createSurface"] = createPayload,
        };

        var content = new JsonObject
        {
            ["surfaceId"] = surfaceId,
        };

        if (!string.IsNullOrWhiteSpace(effective.Target))
        {
            content["target"] = effective.Target;
        }

        content["catalogId"] = catalogId;
        content[effective.ResolveOperationsPropertyName()] = new JsonArray(createOp);
        content["status"] = "streaming";

        if (effective.IncludeRejectedArray)
        {
            content["rejected"] = new JsonArray();
        }

        var snapshot = new ActivitySnapshotEvent
        {
            MessageId = effective.FormatMessageId(surfaceId),
            ActivityType = effective.ActivityType,
            Content = ToJsonElement(content),
            Replace = true,
        };

        return WrapEvent(snapshot);
    }

    public static AgentResponseUpdate ReopenSurface(
        string surfaceId,
        A2uiSurfaceEnvelopeOptions? envelope = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);

        var effective = envelope ?? A2uiSurfaceEnvelopeOptions.Default;

        var patch = new JsonArray
        {
            new JsonObject { ["op"] = "replace", ["path"] = "/status", ["value"] = "streaming" },
        };

        if (effective.IncludeRejectedArray)
        {
            patch.Add(new JsonObject { ["op"] = "replace", ["path"] = "/rejected", ["value"] = new JsonArray() });
        }

        return ActivityDelta(surfaceId, patch, effective);
    }

    public static AgentResponseUpdate UpsertComponents(
        string surfaceId,
        IReadOnlyList<JsonObject> components,
        A2uiSurfaceEnvelopeOptions? envelope = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        ArgumentNullException.ThrowIfNull(components);

        var effective = envelope ?? A2uiSurfaceEnvelopeOptions.Default;

        var operation = new JsonObject
        {
            ["version"] = effective.ProtocolVersion,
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
                ["path"] = effective.FormatOperationsAppendPath(),
                ["value"] = operation,
            },
        };

        return ActivityDelta(surfaceId, patch, effective);
    }

    public static AgentResponseUpdate UpdateDataModel(
        string surfaceId,
        JsonObject dataModel,
        string path = "/",
        A2uiSurfaceEnvelopeOptions? envelope = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);
        ArgumentNullException.ThrowIfNull(dataModel);

        var effective = envelope ?? A2uiSurfaceEnvelopeOptions.Default;

        var operation = new JsonObject
        {
            ["version"] = effective.ProtocolVersion,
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
                ["path"] = effective.FormatOperationsAppendPath(),
                ["value"] = operation,
            },
        };

        return ActivityDelta(surfaceId, patch, effective);
    }

    public static AgentResponseUpdate CloseSurface(
        string surfaceId,
        A2uiSurfaceEnvelopeOptions? envelope = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);

        var effective = envelope ?? A2uiSurfaceEnvelopeOptions.Default;

        var patch = new JsonArray
        {
            new JsonObject { ["op"] = "replace", ["path"] = "/status", ["value"] = "ready" },
        };

        return ActivityDelta(surfaceId, patch, effective);
    }

    public static AgentResponseUpdate Text(string text) =>
        new(new ChatResponseUpdate(ChatRole.Assistant, text));

    public static AgentResponseUpdate WrapEvent(BaseEvent aguiEvent)
    {
        ArgumentNullException.ThrowIfNull(aguiEvent);

        return new AgentResponseUpdate(new ChatResponseUpdate
        {
            Role = ChatRole.Assistant,
            RawRepresentation = aguiEvent,
        });
    }

    private static AgentResponseUpdate ActivityDelta(
        string surfaceId,
        JsonArray patch,
        A2uiSurfaceEnvelopeOptions envelope)
    {
        var delta = new ActivityDeltaEvent
        {
            MessageId = envelope.FormatMessageId(surfaceId),
            ActivityType = envelope.ActivityType,
            Patch = ToJsonElement(patch),
        };

        return WrapEvent(delta);
    }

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
