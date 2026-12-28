using System.Text.Json;
using System.Text.Json.Nodes;
using AGUI.Abstractions;
using Microsoft.Agents.AI;
using Surfacekraft.A2ui.Hosting.AgUi;

namespace Surfacekraft.IntelligentUi.Hosting.AgUi;

/// <summary>
/// Builds AG-UI <see cref="ActivitySnapshotEvent"/>, <see cref="ActivityDeltaEvent"/>, and tool-call
/// lifecycle events for Intelligent UI (wire activity type <c>open-generative-ui</c>), wrapped as
/// <see cref="AgentResponseUpdate"/> for pass-through by <c>MapAGUIServer</c>.
/// </summary>
public static class IntelligentUiSurfaceEmitter
{
    /// <summary>Converts a transport-neutral <see cref="IntelligentUiDelta"/> into an AG-UI <see cref="AgentResponseUpdate"/>.</summary>
    public static AgentResponseUpdate FromDelta(IntelligentUiDelta delta) =>
        FromDelta(delta, cspOptions: null, hostFunctions: null, sandboxEndpointPrefix: null);

    /// <summary>
    /// Converts a transport-neutral <see cref="IntelligentUiDelta"/> into an AG-UI <see cref="AgentResponseUpdate"/>
    /// with optional server-compiled CSP, importmap, and host-function metadata on snapshots.
    /// </summary>
    public static AgentResponseUpdate FromDelta(
        IntelligentUiDelta delta,
        IntelligentUiCspOptions? cspOptions,
        IntelligentUiHostFunctionRegistry? hostFunctions = null,
        string? sandboxEndpointPrefix = null)
    {
        ArgumentNullException.ThrowIfNull(delta);

        return delta.Kind switch
        {
            IntelligentUiDeltaKind.Snapshot => Snapshot(
                delta.MessageId,
                delta.InitialHeight,
                delta.Generating,
                cspOptions,
                hostFunctions,
                sandboxEndpointPrefix),
            IntelligentUiDeltaKind.AddProperty => AddProperty(delta.MessageId, delta.PropertyName!, delta.Value!),
            IntelligentUiDeltaKind.AppendArrayItem => AppendArrayItem(delta.MessageId, delta.PropertyName!, delta.ArrayItem!),
            IntelligentUiDeltaKind.Complete => Complete(delta.MessageId),
            _ => throw new ArgumentOutOfRangeException(nameof(delta), delta.Kind, "Unsupported IntelligentUiDeltaKind."),
        };
    }

    /// <summary>
    /// Emits an AG-UI <see cref="ActivitySnapshotEvent"/> initializing an <c>open-generative-ui</c> activity
    /// with optional server-compiled CSP, ES importmap, and mediated host-function metadata.
    /// </summary>
    public static AgentResponseUpdate Snapshot(
        string messageId,
        double? initialHeight = null,
        bool generating = true,
        IntelligentUiCspOptions? cspOptions = null,
        IntelligentUiHostFunctionRegistry? hostFunctions = null,
        string? sandboxEndpointPrefix = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);

        var content = new JsonObject();
        if (initialHeight is { } height && double.IsFinite(height))
        {
            content["initialHeight"] = height;
        }

        content["generating"] = generating;

        if (cspOptions is { EmitPolicyMetadataOnSnapshot: true })
        {
            content["csp"] = IntelligentUiCspBuilder.BuildPolicy(cspOptions);
            content["importMap"] = IntelligentUiCspBuilder.BuildImportMapJson(cspOptions);
        }

        if (hostFunctions is { HasFunctions: true })
        {
            content["hostFunctions"] = hostFunctions.BuildClientMetadata();
            content["sandboxEndpointPrefix"] = string.IsNullOrWhiteSpace(sandboxEndpointPrefix)
                ? IntelligentUiSandboxEndpointExtensions.DefaultRoutePrefix
                : sandboxEndpointPrefix.TrimEnd('/');
        }

        var snapshot = new ActivitySnapshotEvent
        {
            MessageId = messageId,
            ActivityType = IntelligentUiConstants.ActivityType,
            Content = ToJsonElement(content),
            Replace = true,
        };

        return A2uiSurfaceEmitter.WrapEvent(snapshot);
    }

    /// <summary>
    /// Emits an AG-UI <see cref="ActivityDeltaEvent"/> performing an RFC 6902 <c>add</c> at <c>/{propertyName}</c>.
    /// </summary>
    public static AgentResponseUpdate AddProperty(string messageId, string propertyName, JsonNode value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        ArgumentNullException.ThrowIfNull(value);

        var patch = new JsonArray(
            (JsonNode)new JsonObject
            {
                ["op"] = "add",
                ["path"] = $"/{propertyName}",
                ["value"] = value.DeepClone(),
            });

        return ActivityDelta(messageId, patch);
    }

    /// <summary>
    /// Emits an AG-UI <see cref="ActivityDeltaEvent"/> appending a string value to <c>/{arrayPropertyName}/-</c>.
    /// </summary>
    public static AgentResponseUpdate AppendArrayItem(string messageId, string arrayPropertyName, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        ArgumentException.ThrowIfNullOrWhiteSpace(arrayPropertyName);
        ArgumentNullException.ThrowIfNull(value);

        var patch = new JsonArray(
            (JsonNode)new JsonObject
            {
                ["op"] = "add",
                ["path"] = $"/{arrayPropertyName}/-",
                ["value"] = value,
            });

        return ActivityDelta(messageId, patch);
    }

    /// <summary>
    /// Emits an AG-UI <see cref="ActivityDeltaEvent"/> marking generation complete (<c>/generating = false</c>).
    /// </summary>
    public static AgentResponseUpdate Complete(string messageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        return AddProperty(messageId, "generating", JsonValue.Create(false)!);
    }

    /// <summary>Emits an AG-UI <see cref="ToolCallStartEvent"/> for a <c>generateSandboxedUi</c> invocation.</summary>
    public static AgentResponseUpdate ToolCallStart(
        string toolCallId,
        string toolCallName = IntelligentUiConstants.ToolName,
        string? parentMessageId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolCallId);
        ArgumentException.ThrowIfNullOrWhiteSpace(toolCallName);

        return A2uiSurfaceEmitter.WrapEvent(new ToolCallStartEvent
        {
            ToolCallId = toolCallId,
            ToolCallName = toolCallName,
            ParentMessageId = parentMessageId,
        });
    }

    /// <summary>Emits an AG-UI <see cref="ToolCallArgsEvent"/> carrying a streamed JSON argument delta.</summary>
    public static AgentResponseUpdate ToolCallArgs(string toolCallId, string delta)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolCallId);
        ArgumentNullException.ThrowIfNull(delta);

        return A2uiSurfaceEmitter.WrapEvent(new ToolCallArgsEvent
        {
            ToolCallId = toolCallId,
            Delta = delta,
        });
    }

    /// <summary>Emits an AG-UI <see cref="ToolCallEndEvent"/> terminating a tool call.</summary>
    public static AgentResponseUpdate ToolCallEnd(string toolCallId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolCallId);

        return A2uiSurfaceEmitter.WrapEvent(new ToolCallEndEvent
        {
            ToolCallId = toolCallId,
        });
    }

    /// <summary>
    /// Emits the complete, ordered CopilotKit-compatible <c>open-generative-ui</c> event sequence for a
    /// materialized <see cref="IntelligentUiPayload"/> (used for buffered tool-call fallback and deterministic replay).
    /// </summary>
    public static IEnumerable<AgentResponseUpdate> EmitPayload(
        string toolCallId,
        IntelligentUiPayload payload,
        bool emitToolCallEvents = false,
        string? rawToolArgumentsJson = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolCallId);
        ArgumentNullException.ThrowIfNull(payload);

        var messageId = IntelligentUiConstants.FormatActivityMessageId(toolCallId);

        // Emit ACTIVITY_SNAPSHOT first (matching OpenGenerativeUIMiddleware's hold-until-snapshot contract).
        yield return Snapshot(messageId, payload.InitialHeight, generating: true);

        if (emitToolCallEvents)
        {
            yield return ToolCallStart(toolCallId);
            if (!string.IsNullOrEmpty(rawToolArgumentsJson))
            {
                yield return ToolCallArgs(toolCallId, rawToolArgumentsJson);
            }
        }

        if (!string.IsNullOrWhiteSpace(payload.Title))
        {
            yield return AddProperty(messageId, "title", JsonValue.Create(payload.Title)!);
        }

        if (!string.IsNullOrWhiteSpace(payload.Summary))
        {
            yield return AddProperty(messageId, "summary", JsonValue.Create(payload.Summary)!);
        }

        if (payload.Libraries is { Count: > 0 } libraries)
        {
            yield return AddProperty(messageId, "libraries", new JsonArray());
            foreach (var lib in libraries)
            {
                yield return AppendArrayItem(messageId, "libraries", lib);
            }
        }

        if (payload.PlaceholderMessages is { Count: > 0 } placeholders)
        {
            yield return AddProperty(messageId, "placeholderMessages", new JsonArray());
            foreach (var msg in placeholders)
            {
                yield return AppendArrayItem(messageId, "placeholderMessages", msg);
            }
        }

        if (payload.Css is not null)
        {
            yield return AddProperty(messageId, "css", JsonValue.Create(payload.Css)!);
            yield return AddProperty(messageId, "cssComplete", JsonValue.Create(true)!);
        }

        if (payload.Html is not null)
        {
            if (payload.Html.Length > 0)
            {
                yield return AddProperty(messageId, "html", new JsonArray());
                yield return AppendArrayItem(messageId, "html", payload.Html);
            }

            yield return AddProperty(messageId, "htmlComplete", JsonValue.Create(true)!);
        }

        if (payload.JsFunctions is not null)
        {
            yield return AddProperty(messageId, "jsFunctions", JsonValue.Create(payload.JsFunctions)!);
            yield return AddProperty(messageId, "jsFunctionsComplete", JsonValue.Create(true)!);
        }

        if (payload.JsExpressions is { Count: > 0 } expressions)
        {
            yield return AddProperty(messageId, "jsExpressions", new JsonArray());
            foreach (var expr in expressions)
            {
                yield return AppendArrayItem(messageId, "jsExpressions", expr);
            }

            yield return AddProperty(messageId, "jsExpressionsComplete", JsonValue.Create(true)!);
        }

        yield return Complete(messageId);

        if (emitToolCallEvents)
        {
            yield return ToolCallEnd(toolCallId);
        }
    }

    private static AgentResponseUpdate ActivityDelta(string messageId, JsonArray patch)
    {
        var delta = new ActivityDeltaEvent
        {
            MessageId = messageId,
            ActivityType = IntelligentUiConstants.ActivityType,
            Patch = ToJsonElement(patch),
        };

        return A2uiSurfaceEmitter.WrapEvent(delta);
    }

    private static JsonElement ToJsonElement(JsonNode node)
    {
        using var doc = JsonDocument.Parse(node.ToJsonString());
        return doc.RootElement.Clone();
    }
}
