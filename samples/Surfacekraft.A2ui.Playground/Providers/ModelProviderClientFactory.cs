using System.ClientModel;
using Surfacekraft.A2ui.Playground.Configuration;
using Surfacekraft.McpApps;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Responses;

namespace Surfacekraft.A2ui.Playground.Providers;

public sealed class ModelProviderClientFactory
{
    private readonly IServiceProvider _services;
    private readonly ILoggerFactory? _loggerFactory;

    public ModelProviderClientFactory(IServiceProvider services, ILoggerFactory? loggerFactory = null)
    {
        _services = services;
        _loggerFactory = loggerFactory;
    }

    public IChatClient CreatePipelineChatClient(
        string endpoint,
        string model,
        string apiKey,
        OpenAiApiMode apiMode)
    {
        return CreateBuilder(endpoint, model, apiKey, apiMode)
            .UseOpenTelemetry(loggerFactory: _loggerFactory)
            .UseFunctionInvocation(loggerFactory: _loggerFactory, configure: fi =>
            {
                fi.MaximumIterationsPerRequest = 12;
            })
            .UseMcpApps(loggerFactory: _loggerFactory)
            .Build(_services);
    }

    public IChatClient CreateRawChatClient(
        string endpoint,
        string model,
        string apiKey,
        OpenAiApiMode apiMode)
    {
        return CreateBuilder(endpoint, model, apiKey, apiMode).Build(_services);
    }

    public static string NormalizeBaseEndpoint(string endpoint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(endpoint);
        var trimmed = endpoint.Trim();
        if (trimmed.Contains("${", StringComparison.Ordinal) ||
            !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            return trimmed;
        }

        var path = uri.AbsolutePath.TrimEnd('/');
        if (path.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
        {
            path = path[..^"/chat/completions".Length].TrimEnd('/');
        }
        else if (path.EndsWith("/responses", StringComparison.OrdinalIgnoreCase))
        {
            path = path[..^"/responses".Length].TrimEnd('/');
        }
        else
        {
            return trimmed.TrimEnd('/');
        }

        var builder = new UriBuilder(uri)
        {
            Path = path,
        };
        return builder.Uri.AbsoluteUri.TrimEnd('/');
    }

    private static ChatClientBuilder CreateBuilder(
        string endpoint,
        string model,
        string apiKey,
        OpenAiApiMode apiMode)
    {
        var normalizedEndpoint = NormalizeBaseEndpoint(endpoint);
        var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(normalizedEndpoint) };
        var openAiClient = new OpenAIClient(new ApiKeyCredential(apiKey), clientOptions);

#pragma warning disable OPENAI001
        return apiMode switch
        {
            OpenAiApiMode.Responses => openAiClient
                .GetResponsesClient()
                .AsIChatClient(model)
                .AsBuilder()
                .ConfigureOptions(options =>
                {
                    var previous = options.RawRepresentationFactory;
                    options.RawRepresentationFactory = ctx =>
                    {
                        var raw = previous?.Invoke(ctx) as CreateResponseOptions ?? new CreateResponseOptions();
                        raw.StoredOutputEnabled ??= false;
                        return raw;
                    };
                }),
            _ => openAiClient
                .GetChatClient(model)
                .AsIChatClient()
                .AsBuilder(),
        };
#pragma warning restore OPENAI001
    }
}
