using System.Text.Json;
using System.Text.Json.Nodes;
using AGUI.Abstractions;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Builds AG-UI <see cref="ActivitySnapshotEvent"/>, <see cref="ActivityDeltaEvent"/>,
/// reasoning lifecycle events, and <see cref="global::AGUI.Abstractions.CustomEvent"/> frames
/// wrapped as <see cref="AgentResponseUpdate"/> for pass-through by <c>MapAGUIServer</c>.
/// </summary>
public static class A2uiSurfaceEmitter
{
    /// <summary>Default A2UI protocol version written onto emitted operations.</summary>
    public const string A2uiVersion = A2uiSurfaceEnvelopeOptions.DefaultProtocolVersion;

    /// <summary>Emits an AG-UI <see cref="global::AGUI.Abstractions.CustomEvent"/> with JSON <paramref name="payload"/>.</summary>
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

    /// <summary>Emits an AG-UI <see cref="ReasoningStartEvent"/> opening a reasoning span.</summary>
    public static AgentResponseUpdate ReasoningStart(string messageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        return WrapEvent(new ReasoningStartEvent { MessageId = messageId });
    }

    /// <summary>Emits an AG-UI <see cref="ReasoningMessageStartEvent"/> opening a reasoning message.</summary>
    public static AgentResponseUpdate ReasoningMessageStart(string messageId, string role = "reasoning")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        return WrapEvent(new ReasoningMessageStartEvent { MessageId = messageId, Role = role });
    }

    /// <summary>Emits an AG-UI <see cref="ReasoningMessageContentEvent"/> appending a reasoning text delta.</summary>
    public static AgentResponseUpdate ReasoningMessageContent(string messageId, string delta)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        ArgumentNullException.ThrowIfNull(delta);
        return WrapEvent(new ReasoningMessageContentEvent { MessageId = messageId, Delta = delta });
    }

    /// <summary>Emits an AG-UI <see cref="ReasoningEncryptedValueEvent"/> carrying opaque encrypted reasoning state.</summary>
    public static AgentResponseUpdate ReasoningEncryptedValue(
        string entityId,
        string encryptedValue,
        string subtype = "message")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityId);
        ArgumentException.ThrowIfNullOrWhiteSpace(encryptedValue);
        ArgumentException.ThrowIfNullOrWhiteSpace(subtype);
        return WrapEvent(new ReasoningEncryptedValueEvent
        {
            Subtype = subtype,
            EntityId = entityId,
            EncryptedValue = encryptedValue,
        });
    }

    /// <summary>Emits an AG-UI <see cref="ReasoningMessageEndEvent"/> closing a reasoning message.</summary>
    public static AgentResponseUpdate ReasoningMessageEnd(string messageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        return WrapEvent(new ReasoningMessageEndEvent { MessageId = messageId });
    }

    /// <summary>Emits an AG-UI <see cref="ReasoningEndEvent"/> closing a reasoning span.</summary>
    public static AgentResponseUpdate ReasoningEnd(string messageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        return WrapEvent(new ReasoningEndEvent { MessageId = messageId });
    }

    /// <summary>Emits an AG-UI <see cref="ActivitySnapshotEvent"/> initializing a streaming A2UI surface.</summary>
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
        content[effective.ResolveOperationsPropertyName()] = new JsonArray((JsonNode)createOp);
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

    /// <summary>Emits an AG-UI <see cref="ActivityDeltaEvent"/> setting surface status back to <c>"streaming"</c> for an in-place update.</summary>
    public static AgentResponseUpdate ReopenSurface(
        string surfaceId,
        A2uiSurfaceEnvelopeOptions? envelope = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);

        var effective = envelope ?? A2uiSurfaceEnvelopeOptions.Default;

        var patch = new JsonArray(
            (JsonNode)new JsonObject { ["op"] = "replace", ["path"] = "/status", ["value"] = "streaming" });

        if (effective.IncludeRejectedArray)
        {
            patch.Add((JsonNode)new JsonObject { ["op"] = "replace", ["path"] = "/rejected", ["value"] = new JsonArray() });
        }

        return ActivityDelta(surfaceId, patch, effective);
    }

    /// <summary>Emits an AG-UI <see cref="ActivityDeltaEvent"/> appending an <c>updateComponents</c> operation.</summary>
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

        var patch = new JsonArray(
            (JsonNode)new JsonObject
            {
                ["op"] = "add",
                ["path"] = effective.FormatOperationsAppendPath(),
                ["value"] = operation,
            });

        return ActivityDelta(surfaceId, patch, effective);
    }

    /// <summary>Emits an AG-UI <see cref="ActivityDeltaEvent"/> appending an <c>updateDataModel</c> operation.</summary>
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

        var patch = new JsonArray(
            (JsonNode)new JsonObject
            {
                ["op"] = "add",
                ["path"] = effective.FormatOperationsAppendPath(),
                ["value"] = operation,
            });

        return ActivityDelta(surfaceId, patch, effective);
    }

    /// <summary>Emits an AG-UI <see cref="ActivityDeltaEvent"/> setting surface status to <c>"ready"</c>.</summary>
    public static AgentResponseUpdate CloseSurface(
        string surfaceId,
        A2uiSurfaceEnvelopeOptions? envelope = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);

        var effective = envelope ?? A2uiSurfaceEnvelopeOptions.Default;

        var patch = new JsonArray(
            (JsonNode)new JsonObject { ["op"] = "replace", ["path"] = "/status", ["value"] = "ready" });

        return ActivityDelta(surfaceId, patch, effective);
    }

    /// <summary>Emits an assistant text <see cref="AgentResponseUpdate"/>.</summary>
    public static AgentResponseUpdate Text(string text) =>
        new(new ChatResponseUpdate(ChatRole.Assistant, text));

    /// <summary>
    /// Emits an assistant text <see cref="AgentResponseUpdate"/> bound to <paramref name="messageId"/>
    /// so consecutive streamed deltas coalesce into one AG-UI text message.
    /// </summary>
    public static AgentResponseUpdate Text(string text, string? messageId) =>
        new(new ChatResponseUpdate(ChatRole.Assistant, text)
        {
            MessageId = messageId,
        });

    /// <summary>Wraps a raw AG-UI <see cref="BaseEvent"/> in an <see cref="AgentResponseUpdate"/> for pass-through by <c>MapAGUIServer</c>.</summary>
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
