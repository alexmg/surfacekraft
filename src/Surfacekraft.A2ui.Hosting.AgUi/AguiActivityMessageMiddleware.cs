using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Extracts incoming <c>"role": "activity"</c> and <c>"role": "reasoning"</c> messages from AG-UI
/// <c>RunAgentInput</c> payloads before <c>MapAGUIServer</c> executes.
/// </summary>
/// <remarks>
/// Workaround for <c>AGUI.Abstractions</c> 1.0.0: <c>AGUIChatMessageExtensions.MapChatRole</c>
/// throws <see cref="InvalidOperationException"/> (<c>Unknown chat role: activity</c> /
/// <c>Unknown chat role: reasoning</c>) when <c>RunAgentInputExtensions.ToChatRequestContext</c>
/// converts multi-turn conversations that include prior activity or reasoning messages back from
/// the client. Extracted messages are preserved under <c>forwardedProps._activityMessages</c>
/// and <c>forwardedProps._reasoningMessages</c> so <see cref="AguiConversationInspector"/>
/// still sees every prior surface in full. Remove this workaround once upstream
/// <c>AGUI.Abstractions</c> maps those roles natively.
/// </remarks>
public static class AguiActivityMessageMiddleware
{
    /// <summary>Key under <c>forwardedProps</c> storing extracted AG-UI <c>activity</c> messages.</summary>
    public const string StashedActivitiesKey = "_activityMessages";

    /// <summary>Key under <c>forwardedProps</c> storing extracted AG-UI <c>reasoning</c> messages.</summary>
    public const string StashedReasoningKey = "_reasoningMessages";

    /// <summary>Key under <c>forwardedProps</c> storing the original message count before filtering.</summary>
    public const string OriginalMessageCountKey = "_originalMessageCount";

    /// <summary>
    /// Registers middleware that stashes incoming <c>activity</c> and <c>reasoning</c> messages under
    /// <c>forwardedProps</c> on <c>POST</c> requests to <paramref name="runPath"/> before
    /// <c>MapAGUIServer</c> processes them.
    /// </summary>
    public static IApplicationBuilder UseAguiActivityMessageCompatibility(
        this IApplicationBuilder app,
        PathString runPath)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app.Use(async (context, next) =>
        {
            if (!HttpMethods.IsPost(context.Request.Method) ||
                !context.Request.Path.Equals(runPath, StringComparison.OrdinalIgnoreCase))
            {
                await next(context);
                return;
            }

            byte[] originalBytes;
            using (var buffer = new MemoryStream())
            {
                await context.Request.Body.CopyToAsync(buffer, context.RequestAborted);
                originalBytes = buffer.ToArray();
            }

            var outgoingBytes = RewriteIfContainsActivityMessages(originalBytes);
            await using var replacementBody = new MemoryStream(outgoingBytes, writable: false);
            context.Request.Body = replacementBody;
            context.Request.ContentLength = outgoingBytes.Length;

            await next(context);
        });
    }

    /// <summary>
    /// Rewrites a serialized <c>RunAgentInput</c> payload by moving <c>role: "activity"</c> and
    /// <c>role: "reasoning"</c> entries from <c>messages</c> into <c>forwardedProps._activityMessages</c>
    /// and <c>forwardedProps._reasoningMessages</c>.
    /// </summary>
    public static byte[] RewriteIfContainsActivityMessages(byte[] bodyBytes)
    {
        ArgumentNullException.ThrowIfNull(bodyBytes);

        if (bodyBytes.Length == 0)
        {
            return bodyBytes;
        }

        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(bodyBytes);
        }
        catch (JsonException)
        {
            return bodyBytes;
        }

        if (parsed is not JsonObject root || root["messages"] is not JsonArray messages)
        {
            return bodyBytes;
        }

        var stashedActivities = new JsonArray();
        var stashedReasoning = new JsonArray();
        var filtered = new JsonArray();
        var originalCount = messages.Count;

        for (var i = 0; i < originalCount; i++)
        {
            var item = messages[i];
            if (item is JsonObject msgObj &&
                msgObj["role"] is JsonValue roleVal &&
                roleVal.TryGetValue<string>(out var role))
            {
                if (string.Equals(role, "activity", StringComparison.OrdinalIgnoreCase))
                {
                    stashedActivities.Add((JsonNode)new JsonObject
                    {
                        ["messageIndex"] = i,
                        ["message"] = msgObj.DeepClone(),
                    });
                    continue;
                }

                if (string.Equals(role, "reasoning", StringComparison.OrdinalIgnoreCase))
                {
                    stashedReasoning.Add((JsonNode)new JsonObject
                    {
                        ["messageIndex"] = i,
                        ["message"] = msgObj.DeepClone(),
                    });
                    continue;
                }
            }

            if (item is not null)
            {
                filtered.Add(item.DeepClone());
            }
        }

        if (stashedActivities.Count == 0 && stashedReasoning.Count == 0)
        {
            return bodyBytes;
        }

        root["messages"] = filtered;

        var forwardedProps = root["forwardedProps"] as JsonObject ?? new JsonObject();
        if (stashedActivities.Count > 0)
        {
            forwardedProps[StashedActivitiesKey] = stashedActivities;
        }

        if (stashedReasoning.Count > 0)
        {
            forwardedProps[StashedReasoningKey] = stashedReasoning;
        }

        forwardedProps[OriginalMessageCountKey] = originalCount;
        root["forwardedProps"] = forwardedProps;

        return Encoding.UTF8.GetBytes(root.ToJsonString());
    }
}
