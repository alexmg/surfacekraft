using System.Text.Json;
using AGUI.Abstractions;
using Microsoft.Extensions.AI;
using Surfacekraft.A2ui.Extensions.AI;

namespace Surfacekraft.A2ui.Playground.Agent;

internal sealed record PlaygroundValidationPolicy(
    bool Strict,
    int MaxCompileRetries,
    bool EnableExpressToDirectJsonFallback)
{
    public const int DefaultMaxCompileRetries = 1;
    public const bool DefaultEnableFallback = true;

    public string ValidationMode => Strict ? "strict" : "repair";

    public static PlaygroundValidationPolicy StrictPolicy { get; } = new(
        Strict: true,
        MaxCompileRetries: 0,
        EnableExpressToDirectJsonFallback: false);

    public ChatOptions ApplyTo(ChatOptions chatOptions)
    {
        ArgumentNullException.ThrowIfNull(chatOptions);
        return chatOptions.WithA2ui(req =>
        {
            req.MaxCompileRetries = MaxCompileRetries;
            req.EnableExpressToDirectJsonFallback = EnableExpressToDirectJsonFallback;
        });
    }

    public static PlaygroundValidationPolicy Resolve(
        RunAgentInput? runInput,
        A2uiChatClientOptions? defaults = null) =>
        Resolve(runInput?.ForwardedProperties, defaults);

    public static PlaygroundValidationPolicy Resolve(
        JsonElement? forwardedProps,
        A2uiChatClientOptions? defaults = null)
    {
        var defaultRetries = defaults is { MaxCompileRetries: >= 0 }
            ? defaults.MaxCompileRetries
            : DefaultMaxCompileRetries;
        var defaultFallback = defaults?.EnableExpressToDirectJsonFallback ?? DefaultEnableFallback;

        if (forwardedProps is not { ValueKind: JsonValueKind.Object } root)
        {
            return new PlaygroundValidationPolicy(
                Strict: defaultRetries == 0 && !defaultFallback,
                MaxCompileRetries: defaultRetries,
                EnableExpressToDirectJsonFallback: defaultFallback);
        }

        if (root.TryGetProperty("strict", out var strictProp))
        {
            if (strictProp.ValueKind == JsonValueKind.True)
            {
                return StrictPolicy;
            }

            if (strictProp.ValueKind == JsonValueKind.False)
            {
                return ApplyExplicitOverrides(root, defaultRetries, defaultFallback);
            }
        }

        if (root.TryGetProperty("validationMode", out var modeProp) &&
            modeProp.ValueKind == JsonValueKind.String)
        {
            var mode = modeProp.GetString()?.Trim();
            if (string.Equals(mode, "strict", StringComparison.OrdinalIgnoreCase))
            {
                return StrictPolicy;
            }

            if (string.Equals(mode, "repair", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(mode, "fallback", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(mode, "auto", StringComparison.OrdinalIgnoreCase))
            {
                return ApplyExplicitOverrides(root, defaultRetries, defaultFallback);
            }
        }

        return ApplyExplicitOverrides(root, defaultRetries, defaultFallback);
    }

    private static PlaygroundValidationPolicy ApplyExplicitOverrides(
        JsonElement root,
        int defaultRetries,
        bool defaultFallback)
    {
        var maxRetries = defaultRetries;
        if (root.TryGetProperty("maxCompileRetries", out var retriesProp) &&
            retriesProp.ValueKind == JsonValueKind.Number &&
            retriesProp.TryGetInt32(out var parsedRetries) &&
            parsedRetries >= 0)
        {
            maxRetries = parsedRetries;
        }

        var enableFallback = defaultFallback;
        if (root.TryGetProperty("enableExpressToDirectJsonFallback", out var fallbackProp) &&
            fallbackProp.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            enableFallback = fallbackProp.GetBoolean();
        }

        return new PlaygroundValidationPolicy(
            Strict: maxRetries == 0 && !enableFallback,
            MaxCompileRetries: maxRetries,
            EnableExpressToDirectJsonFallback: enableFallback);
    }
}
