using System.Text.Json.Nodes;
using Surfacekraft.A2ui.Playground.Agent;
using Surfacekraft.A2ui.Playground.Configuration;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenAI.Chat;
using OpenAI.Responses;

namespace Surfacekraft.A2ui.Playground.Tests;

public sealed class OpenAiApiModeTests
{
    [Theory]
    [InlineData(null, OpenAiApiMode.Chat)]
    [InlineData("", OpenAiApiMode.Chat)]
    [InlineData("  ", OpenAiApiMode.Chat)]
    [InlineData("chat", OpenAiApiMode.Chat)]
    [InlineData("CHAT", OpenAiApiMode.Chat)]
    [InlineData("chat-completions", OpenAiApiMode.Chat)]
    [InlineData("chat_completions", OpenAiApiMode.Chat)]
    [InlineData("chatcompletions", OpenAiApiMode.Chat)]
    [InlineData("responses", OpenAiApiMode.Responses)]
    [InlineData("Responses", OpenAiApiMode.Responses)]
    [InlineData(" response ", OpenAiApiMode.Responses)]
    public void FromConfiguration_ParsesOpenAiApiMode(string? configuredValue, OpenAiApiMode expected)
    {
        var values = new Dictionary<string, string?>();
        if (configuredValue is not null)
        {
            values["OPENAI_API_MODE"] = configuredValue;
        }

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

        var options = PlaygroundOptions.FromConfiguration(config);

        options.OpenAiApiMode.Should().Be(expected);
    }

    [Fact]
    public void FromConfiguration_ThrowsOnInvalidOpenAiApiMode()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OPENAI_API_MODE"] = "assistants",
            })
            .Build();

        var act = () => PlaygroundOptions.FromConfiguration(config);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*OPENAI_API_MODE*");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("chat")]
    public void PlaygroundHost_ResolvesChatClient_WhenApiModeIsUnsetOrChat(string? apiMode)
    {
        using var factory = CreateFactory(apiMode, "https://example.invalid/v1");
        var chatClient = factory.Services.GetRequiredService<IChatClient>();

        chatClient.GetService<ChatClient>().Should().NotBeNull();
#pragma warning disable OPENAI001
        chatClient.GetService<ResponsesClient>().Should().BeNull();
#pragma warning restore OPENAI001
    }

    [Fact]
    public void PlaygroundHost_ResolvesResponsesClient_WhenApiModeIsResponses()
    {
        using var factory = CreateFactory("responses", "https://example.invalid/v1");
        var chatClient = factory.Services.GetRequiredService<IChatClient>();

#pragma warning disable OPENAI001
        chatClient.GetService<ResponsesClient>().Should().NotBeNull();
#pragma warning restore OPENAI001
        chatClient.GetService<ChatClient>().Should().BeNull();
    }

    [Fact]
    public async Task PlaygroundHost_ResponsesMode_TargetsResponsesEndpointWithStoreDisabled()
    {
        string? capturedPath = null;
        string? capturedBody = null;

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var stubServer = builder.Build();
        stubServer.MapPost("/v1/responses", async (HttpRequest request) =>
        {
            capturedPath = request.Path.Value;
            using var reader = new StreamReader(request.Body);
            capturedBody = await reader.ReadToEndAsync();
            return Results.Json(new
            {
                id = "resp_test_1",
                @object = "response",
                created_at = 1700000000,
                status = "completed",
                model = "gpt-test-model",
                output = new object[]
                {
                    new
                    {
                        id = "msg_test_1",
                        type = "message",
                        status = "completed",
                        role = "assistant",
                        content = new object[]
                        {
                            new
                            {
                                type = "output_text",
                                text = "ok",
                                annotations = Array.Empty<object>(),
                            },
                        },
                    },
                },
            });
        });

        await stubServer.StartAsync();
        var serverAddress = stubServer.Services
            .GetRequiredService<IServer>()
            .Features
            .Get<IServerAddressesFeature>()!
            .Addresses
            .Single();

        using var factory = CreateFactory("responses", $"{serverAddress}/v1");
        var chatClient = factory.Services.GetRequiredService<IChatClient>();

        var response = await chatClient.GetResponseAsync("hello");

        response.Text.Should().Be("ok");
        capturedPath.Should().Be("/v1/responses");
        capturedBody.Should().NotBeNullOrWhiteSpace();
        var payload = JsonNode.Parse(capturedBody!)!.AsObject();
        payload["model"]!.GetValue<string>().Should().Be("gpt-test-model");
        payload["store"]!.GetValue<bool>().Should().BeFalse();
    }

    private static WebApplicationFactory<A2uiPlaygroundAgent> CreateFactory(string? apiMode, string endpoint) =>
        new WebApplicationFactory<A2uiPlaygroundAgent>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("OPENAI_ENDPOINT", endpoint);
            builder.UseSetting("OPENAI_MODEL", "gpt-test-model");
            builder.UseSetting("OPENAI_API_KEY", "test-key");
            if (apiMode is not null)
            {
                builder.UseSetting("OPENAI_API_MODE", apiMode);
            }

            builder.UseSetting("PLAYGROUND_FRONTEND_URL", "http://127.0.0.1:3199");
            builder.UseSetting("CODE_ANALYZER_ENABLED", "false");
            builder.UseSetting("MCP_APPS_DEMO_ENABLED", "false");
            builder.UseSetting("PLAYGROUND_MCP_CONFIG_PATH", Path.Combine(Path.GetTempPath(), $"a2ui-pg-test-{Guid.NewGuid():N}", "mcp.json"));
            builder.UseSetting("PLAYGROUND_PROVIDERS_CONFIG_PATH", Path.Combine(Path.GetTempPath(), $"a2ui-pg-test-{Guid.NewGuid():N}", "providers.json"));
        });
}
