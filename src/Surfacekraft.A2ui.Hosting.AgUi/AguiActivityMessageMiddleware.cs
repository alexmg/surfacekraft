using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Surfacekraft.A2ui.Hosting.AgUi;

/// <summary>
/// Extracts incoming <c>"role": "activity"</c> messages from AG-UI <c>RunAgentInput</c> payloads
/// before <c>MapAGUIServer</c> executes.
/// </summary>
/// <remarks>
/// Workaround for <c>AGUI.Abstractions</c> 1.0.0: <c>AGUIChatMessageExtensions.MapChatRole</c>
/// throws <see cref="InvalidOperationException"/> (<c>Unknown chat role: activity</c>) when
/// <c>RunAgentInputExtensions.ToChatRequestContext</c> converts multi-turn conversations that
/// include prior A2UI surface activity messages back from the client.
/// Extracted activity messages are preserved under <c>forwardedProps._activityMessages</c> so
/// <see cref="AguiConversationInspector"/> still sees every prior surface in full.
/// Remove this middleware once upstream <c>AGUI.Abstractions</c> maps the <c>activity</c> role.
/// </remarks>
public static class AguiActivityMessageMiddleware
{
    /// <summary>Key under <c>forwardedProps</c> storing extracted AG-UI <c>activity</c> messages.</summary>
    public const string StashedActivitiesKey = "_activityMessages";

    /// <summary>Key under <c>forwardedProps</c> storing the original message count before filtering.</summary>
    public const string OriginalMessageCountKey = "_originalMessageCount";

    /// <summary>
    /// Registers middleware that stashes incoming <c>activity</c> messages under <c>forwardedProps</c>
    /// on <c>POST</c> requests to <paramref name="runPath"/> before <c>MapAGUIServer</c> processes them.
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
    /// Rewrites a serialized <c>RunAgentInput</c> payload by moving <c>role: "activity"</c> entries
    /// from <c>messages</c> into <c>forwardedProps._activityMessages</c>.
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

        var stashed = new JsonArray();
        var filtered = new JsonArray();
        var originalCount = messages.Count;

        for (var i = 0; i < originalCount; i++)
        {
            var item = messages[i];
            if (item is JsonObject msgObj &&
                msgObj["role"] is JsonValue roleVal &&
                roleVal.TryGetValue<string>(out var role) &&
                string.Equals(role, "activity", StringComparison.OrdinalIgnoreCase))
            {
                stashed.Add((JsonNode)new JsonObject
                {
                    ["messageIndex"] = i,
                    ["message"] = msgObj.DeepClone(),
                });
            }
            else if (item is not null)
            {
                filtered.Add(item.DeepClone());
            }
        }

        if (stashed.Count == 0)
        {
            return bodyBytes;
        }

        root["messages"] = filtered;

        var forwardedProps = root["forwardedProps"] as JsonObject ?? new JsonObject();
        forwardedProps[StashedActivitiesKey] = stashed;
        forwardedProps[OriginalMessageCountKey] = originalCount;
        root["forwardedProps"] = forwardedProps;

        return Encoding.UTF8.GetBytes(root.ToJsonString());
    }
}
