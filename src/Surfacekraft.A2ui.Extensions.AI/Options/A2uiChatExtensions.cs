using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace Surfacekraft.A2ui.Extensions.AI;

/// <summary>
/// Convenience extensions for attaching per-request A2UI options and reading A2UI outputs from
/// <see cref="ChatOptions"/>, <see cref="ChatResponse"/>, and <see cref="ChatResponseUpdate"/>.
/// </summary>
public static class A2uiChatExtensions
{
    /// <summary>Attaches <paramref name="requestOptions"/> to <see cref="ChatOptions.AdditionalProperties"/>.</summary>
    public static ChatOptions WithA2ui(this ChatOptions options, A2uiChatRequestOptions requestOptions)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(requestOptions);

        options.AdditionalProperties ??= new AdditionalPropertiesDictionary();
        options.AdditionalProperties[A2uiChatProperties.RequestOptionsKey] = requestOptions;
        return options;
    }

    /// <summary>Configures or updates per-request <see cref="A2uiChatRequestOptions"/> on <paramref name="options"/>.</summary>
    public static ChatOptions WithA2ui(this ChatOptions options, Action<A2uiChatRequestOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(configure);

        var requestOptions = options.TryGetA2uiOptions(out var existing) && existing is not null
            ? existing
            : new A2uiChatRequestOptions();
        configure(requestOptions);
        return options.WithA2ui(requestOptions);
    }

    /// <summary>Attempts to retrieve <see cref="A2uiChatRequestOptions"/> from <paramref name="options"/>.</summary>
    public static bool TryGetA2uiOptions(this ChatOptions? options, out A2uiChatRequestOptions? requestOptions)
    {
        if (options?.AdditionalProperties is { } props &&
            props.TryGetValue(A2uiChatProperties.RequestOptionsKey, out var value) &&
            value is A2uiChatRequestOptions typed)
        {
            requestOptions = typed;
            return true;
        }

        requestOptions = null;
        return false;
    }

    /// <summary>Extracts the final <see cref="A2uiChatResult"/> from <paramref name="response"/>, if present.</summary>
    public static A2uiChatResult? GetA2uiResult(this ChatResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        if (response.AdditionalProperties is { } props &&
            props.TryGetValue(A2uiChatProperties.ResultKey, out var val) &&
            val is A2uiChatResult result)
        {
            return result;
        }

        for (var i = response.Messages.Count - 1; i >= 0; i--)
        {
            var content = response.Messages[i].Contents.OfType<A2uiResultContent>().LastOrDefault();
            if (content is not null)
            {
                return content.Result;
            }
        }

        return null;
    }

    /// <summary>Extracts all compiled A2UI protocol messages from <paramref name="response"/>.</summary>
    public static IReadOnlyList<JsonObject> GetA2uiMessages(this ChatResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        var result = response.GetA2uiResult();
        if (result is not null)
        {
            return result.Messages;
        }

        var messages = new List<JsonObject>();
        foreach (var msg in response.Messages)
        {
            foreach (var content in msg.Contents.OfType<A2uiMessagesContent>())
            {
                messages.AddRange(content.Messages);
            }
        }

        return messages;
    }

    /// <summary>Extracts the final <see cref="A2uiChatResult"/> from a streaming <paramref name="update"/>, if present.</summary>
    public static A2uiChatResult? GetA2uiResult(this ChatResponseUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);

        if (update.AdditionalProperties is { } props &&
            props.TryGetValue(A2uiChatProperties.ResultKey, out var val) &&
            val is A2uiChatResult result)
        {
            return result;
        }

        return update.Contents.OfType<A2uiResultContent>().LastOrDefault()?.Result;
    }

    /// <summary>Extracts any compiled A2UI protocol messages carried by a streaming <paramref name="update"/>.</summary>
    public static IReadOnlyList<JsonObject> GetA2uiMessages(this ChatResponseUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);

        var messages = new List<JsonObject>();
        foreach (var content in update.Contents.OfType<A2uiMessagesContent>())
        {
            messages.AddRange(content.Messages);
        }

        return messages;
    }
}
