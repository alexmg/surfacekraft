using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Surfacekraft.A2ui.Playground.Agent;
using Surfacekraft.A2ui.Playground.Catalogs;
using Surfacekraft.A2ui.Playground.Providers;

namespace Surfacekraft.A2ui.Playground.Tests;

public sealed class ModelProviderPlaygroundTests
{
    private const string PlaygroundCatalogId = CatalogService.PlaygroundCatalogId;

    private sealed class MultiProviderFactory : WebApplicationFactory<A2uiPlaygroundAgent>
    {
        private readonly string _providersConfigPath;
        private readonly string _mcpConfigPath;
        private readonly Dictionary<string, string?> _settings;

        public MultiProviderFactory(
            string providersConfigPath,
            Dictionary<string, string?>? settings = null)
        {
            _providersConfigPath = providersConfigPath;
            _mcpConfigPath = Path.Combine(Path.GetDirectoryName(providersConfigPath)!, "mcp.json");
            _settings = settings ?? new Dictionary<string, string?>();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("OPENAI_ENDPOINT", "");
            builder.UseSetting("OPENAI_MODEL", "");
            builder.UseSetting("OPENAI_API_KEY", "");
            builder.UseSetting("PLAYGROUND_FRONTEND_URL", "http://127.0.0.1:3199");
            builder.UseSetting("CODE_ANALYZER_ENABLED", "false");
            builder.UseSetting("MCP_APPS_DEMO_ENABLED", "false");
            builder.UseSetting("PLAYGROUND_MCP_CONFIG_PATH", _mcpConfigPath);
            builder.UseSetting("PLAYGROUND_MCP_ALLOW_STDIO", "false");
            builder.UseSetting("PLAYGROUND_PROVIDERS_CONFIG_PATH", _providersConfigPath);

            foreach (var (key, value) in _settings)
            {
                builder.UseSetting(key, value);
            }
        }
    }

    [Fact]
    public async Task Discovery_EmitsAllConfiguredProfilesWithAvailabilityAndNeverLeaksSecrets()
    {
        var tempDir = CreateTempDir();
        try
        {
            var providersPath = Path.Combine(tempDir, "providers.json");
            var settings = new Dictionary<string, string?>
            {
                ["OPENAI_ENDPOINT"] = "https://env.example.invalid/v1",
                ["OPENAI_MODEL"] = "env-gpt-model",
                ["OPENAI_API_KEY"] = "sk-env-super-secret",
                ["OPENAI_API_MODE"] = "chat",
                ["Providers:DefaultProviderId"] = "team-responses",
                ["Providers:Profiles:0:Id"] = "team-responses",
                ["Providers:Profiles:0:Label"] = "Team Responses",
                ["Providers:Profiles:0:Endpoint"] = "https://team.example.invalid/v1",
                ["Providers:Profiles:0:Model"] = "gpt-5.4",
                ["Providers:Profiles:0:ApiKey"] = "sk-seeded-super-secret",
                ["Providers:Profiles:0:ApiMode"] = "responses",
                ["Providers:Profiles:0:Note"] = "Seeded team model",
                ["Providers:Profiles:1:Id"] = "missing-env",
                ["Providers:Profiles:1:Label"] = "Missing Env Secret",
                ["Providers:Profiles:1:Endpoint"] = "https://missing.example.invalid/v1",
                ["Providers:Profiles:1:Model"] = "claude-sonnet",
                ["Providers:Profiles:1:ApiKey"] = "${UNSET_PROVIDER_SECRET_FOR_TEST}",
                ["Providers:Profiles:2:Id"] = "disabled-model",
                ["Providers:Profiles:2:Label"] = "Disabled Model",
                ["Providers:Profiles:2:Endpoint"] = "https://disabled.example.invalid/v1",
                ["Providers:Profiles:2:Model"] = "gpt-disabled",
                ["Providers:Profiles:2:ApiKey"] = "sk-disabled-secret",
                ["Providers:Profiles:2:Enabled"] = "false",
                ["Providers:Profiles:3:Id"] = "local-ollama",
                ["Providers:Profiles:3:Label"] = "Local Ollama",
                ["Providers:Profiles:3:Endpoint"] = "http://127.0.0.1:11434/v1",
                ["Providers:Profiles:3:Model"] = "qwen3:8b",
                ["Providers:Profiles:4:Id"] = "remote-nokey",
                ["Providers:Profiles:4:Label"] = "Remote Without Key",
                ["Providers:Profiles:4:Endpoint"] = "https://nokey.example.invalid/v1",
                ["Providers:Profiles:4:Model"] = "gpt-nokey",
                ["Providers:Profiles:5:Id"] = "bad-url",
                ["Providers:Profiles:5:Label"] = "Bad URL",
                ["Providers:Profiles:5:Endpoint"] = "not-a-valid-url",
                ["Providers:Profiles:5:Model"] = "gpt-bad",
                ["Providers:Profiles:5:ApiKey"] = "sk-bad-url-secret",
            };

            using var factory = new MultiProviderFactory(providersPath, settings);
            using var client = factory.CreateClient();

            var modelsRaw = await client.GetStringAsync("/api/models");
            modelsRaw.Should().NotContain("sk-env-super-secret");
            modelsRaw.Should().NotContain("sk-seeded-super-secret");
            modelsRaw.Should().NotContain("sk-disabled-secret");

            var modelsJson = JsonNode.Parse(modelsRaw)!.AsObject();
            modelsJson["defaultModel"]!.GetValue<string>().Should().Be("team-responses");
            var models = modelsJson["models"]!.AsArray().OfType<JsonObject>().ToDictionary(
                m => m["id"]!.GetValue<string>(),
                StringComparer.OrdinalIgnoreCase);

            models.Keys.Should().Contain(["env-gpt-model", "team-responses", "missing-env", "disabled-model", "local-ollama", "remote-nokey", "bad-url"]);

            models["env-gpt-model"]["available"]!.GetValue<bool>().Should().BeTrue();
            models["env-gpt-model"]["origin"]!.GetValue<string>().Should().Be("env");
            models["env-gpt-model"]["apiMode"]!.GetValue<string>().Should().Be("chat");

            models["team-responses"]["available"]!.GetValue<bool>().Should().BeTrue();
            models["team-responses"]["isDefault"]!.GetValue<bool>().Should().BeTrue();
            models["team-responses"]["origin"]!.GetValue<string>().Should().Be("seeded");
            models["team-responses"]["apiMode"]!.GetValue<string>().Should().Be("responses");
            models["team-responses"]["note"]!.GetValue<string>().Should().Be("Seeded team model");
            models["team-responses"]["model"]!.GetValue<string>().Should().Be("gpt-5.4");

            models["missing-env"]["available"]!.GetValue<bool>().Should().BeFalse();
            models["missing-env"]["reason"]!.GetValue<string>().Should().Contain("UNSET_PROVIDER_SECRET_FOR_TEST");

            models["disabled-model"]["available"]!.GetValue<bool>().Should().BeFalse();
            models["disabled-model"]["reason"]!.GetValue<string>().Should().Contain("Disabled");

            models["local-ollama"]["available"]!.GetValue<bool>().Should().BeTrue();
            models["local-ollama"]["reason"].Should().BeNull();

            models["remote-nokey"]["available"]!.GetValue<bool>().Should().BeFalse();
            models["remote-nokey"]["reason"]!.GetValue<string>().Should().Contain("API key");

            models["bad-url"]["available"]!.GetValue<bool>().Should().BeFalse();
            models["bad-url"]["reason"]!.GetValue<string>().Should().Contain("Invalid endpoint URL");

            var providersRaw = await client.GetStringAsync("/api/providers");
            providersRaw.Should().NotContain("sk-env-super-secret");
            providersRaw.Should().NotContain("sk-seeded-super-secret");
            providersRaw.Should().NotContain("sk-disabled-secret");

            var providersJson = JsonNode.Parse(providersRaw)!.AsObject();
            var seeded = providersJson["providers"]!.AsArray().OfType<JsonObject>()
                .Single(p => p["id"]!.GetValue<string>() == "team-responses");
            seeded["apiKey"]!.GetValue<string>().Should().Be("••••");
            seeded["hasApiKey"]!.GetValue<bool>().Should().BeTrue();
        }
        finally
        {
            CleanupDir(tempDir);
        }
    }

    [Fact]
    public async Task PerRunRouting_RoutesEachRunToSelectedProviderEndpointAndApiMode()
    {
        var tempDir = CreateTempDir();
        try
        {
            string? chatPath = null;
            string? chatBody = null;
            string? responsesPath = null;
            string? responsesBody = null;

            await using var chatStub = await StartChatCompletionsStubAsync(
                "alpha-chat-model",
                "Hello from Chat",
                (path, body) =>
                {
                    chatPath = path;
                    chatBody = body;
                },
                streamReplyText: "<a2ui>\nroot = Column([hdr])\nhdr = Heading(\"Hello from Chat\")\n</a2ui>");
            await using var responsesStub = await StartResponsesStubAsync(
                "beta-responses-model",
                "Hello from Responses",
                (path, body) =>
                {
                    responsesPath = path;
                    responsesBody = body;
                },
                streamReplyText: "<a2ui>\nroot = Column([hdr])\nhdr = Heading(\"Hello from Responses\")\n</a2ui>");

            var providersPath = Path.Combine(tempDir, "providers.json");
            var settings = new Dictionary<string, string?>
            {
                ["Providers:DefaultProviderId"] = "alpha",
                ["Providers:Profiles:0:Id"] = "alpha",
                ["Providers:Profiles:0:Label"] = "Alpha Chat",
                ["Providers:Profiles:0:Endpoint"] = $"{GetBaseUrl(chatStub)}/v1",
                ["Providers:Profiles:0:Model"] = "alpha-chat-model",
                ["Providers:Profiles:0:ApiKey"] = "key-alpha",
                ["Providers:Profiles:0:ApiMode"] = "chat",
                ["Providers:Profiles:1:Id"] = "beta",
                ["Providers:Profiles:1:Label"] = "Beta Responses",
                ["Providers:Profiles:1:Endpoint"] = $"{GetBaseUrl(responsesStub)}/v1",
                ["Providers:Profiles:1:Model"] = "beta-responses-model",
                ["Providers:Profiles:1:ApiKey"] = "key-beta",
                ["Providers:Profiles:1:ApiMode"] = "responses",
                ["Providers:Profiles:2:Id"] = "off-profile",
                ["Providers:Profiles:2:Label"] = "Disabled Profile",
                ["Providers:Profiles:2:Endpoint"] = $"{GetBaseUrl(chatStub)}/v1",
                ["Providers:Profiles:2:Model"] = "disabled-model",
                ["Providers:Profiles:2:ApiKey"] = "key-off",
                ["Providers:Profiles:2:Enabled"] = "false",
            };

            using var factory = new MultiProviderFactory(providersPath, settings);
            using var client = factory.CreateClient();

            // Direct IChatClient routing by ModelId
            var router = factory.Services.GetRequiredService<IChatClient>();
            var directChat = await router.GetResponseAsync("hi", new ChatOptions { ModelId = "alpha" });
            directChat.Text.Should().Be("Hello from Chat");
            chatPath.Should().Be("/v1/chat/completions");
            JsonNode.Parse(chatBody!)!["model"]!.GetValue<string>().Should().Be("alpha-chat-model");

            var directResponses = await router.GetResponseAsync("hi", new ChatOptions { ModelId = "beta" });
            directResponses.Text.Should().Be("Hello from Responses");
            responsesPath.Should().Be("/v1/responses");
            var directRespPayload = JsonNode.Parse(responsesBody!)!.AsObject();
            directRespPayload["model"]!.GetValue<string>().Should().Be("beta-responses-model");
            directRespPayload["store"]!.GetValue<bool>().Should().BeFalse();

            // Unavailable / unknown selection via IChatClient throws clear exception
            var disabledAct = async () => await router.GetResponseAsync("hi", new ChatOptions { ModelId = "off-profile" });
            await disabledAct.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Disabled Profile*");

            var unknownAct = async () => await router.GetResponseAsync("hi", new ChatOptions { ModelId = "missing-id" });
            await unknownAct.Should().ThrowAsync<InvalidOperationException>().WithMessage("*missing-id*");

            // AG-UI /run routing with forwardedProps.model + a2ui.pipeline model label telemetry
            chatBody = null;
            responsesBody = null;

            var alphaRunEvents = await PostRunAsync(client, "alpha", "Say hi");
            alphaRunEvents.Should().Contain(e => (string?)e["type"] == "RUN_FINISHED");
            JsonNode.Parse(chatBody!)!["model"]!.GetValue<string>().Should().Be("alpha-chat-model");
            FindPipelineStartModel(alphaRunEvents).Should().Be("alpha-chat-model");

            var betaRunEvents = await PostRunAsync(client, "beta", "Say hi");
            betaRunEvents.Should().Contain(e => (string?)e["type"] == "RUN_FINISHED");
            var betaPayload = JsonNode.Parse(responsesBody!)!.AsObject();
            betaPayload["model"]!.GetValue<string>().Should().Be("beta-responses-model");
            betaPayload["store"]!.GetValue<bool>().Should().BeFalse();
            FindPipelineStartModel(betaRunEvents).Should().Be("beta-responses-model");

            // Unknown provider during AG-UI run surfaces RUN_ERROR cleanly
            var errResp = await client.PostAsJsonAsync("/api/agui/agent/default/run", new
            {
                threadId = $"t-{Guid.NewGuid():N}",
                runId = $"r-{Guid.NewGuid():N}",
                messages = new[] { new { id = "u1", role = "user", content = "Say hi" } },
                forwardedProps = new { catalogId = PlaygroundCatalogId, format = "express", model = "no-such-model" },
            });
            var errEvents = await ParseSseEventsAsync(errResp);
            errEvents.Should().Contain(e => (string?)e["type"] == "RUN_ERROR");
        }
        finally
        {
            CleanupDir(tempDir);
        }
    }

    [Fact]
    public async Task RuntimeManagementApi_CrudPersistenceMaskingOverridesAndTestConnection_WorkEndToEnd()
    {
        var tempDir = CreateTempDir();
        try
        {
            await using var chatStub = await StartChatCompletionsStubAsync("runtime-chat-model", "ok");
            await using var responsesStub = await StartResponsesStubAsync("seeded-model", "ok");

            var providersPath = Path.Combine(tempDir, "providers.json");
            var settings = new Dictionary<string, string?>
            {
                ["Providers:Profiles:0:Id"] = "seeded-one",
                ["Providers:Profiles:0:Label"] = "Seeded One",
                ["Providers:Profiles:0:Endpoint"] = $"{GetBaseUrl(responsesStub)}/v1",
                ["Providers:Profiles:0:Model"] = "seeded-model",
                ["Providers:Profiles:0:ApiKey"] = "sk-seeded-key",
                ["Providers:Profiles:0:ApiMode"] = "chat",
            };

            using (var factory = new MultiProviderFactory(providersPath, settings))
            using (var client = factory.CreateClient())
            {
                // Test unsaved draft connection before saving
                var draftTest = await client.PostAsJsonAsync("/api/providers/test", new
                {
                    endpoint = $"{GetBaseUrl(chatStub)}/v1",
                    model = "runtime-chat-model",
                    apiKey = "sk-runtime-secret",
                    apiMode = "chat",
                });
                draftTest.StatusCode.Should().Be(HttpStatusCode.OK);
                var draftJson = JsonNode.Parse(await draftTest.Content.ReadAsStringAsync())!.AsObject();
                draftJson["ok"]!.GetValue<bool>().Should().BeTrue();
                draftJson["replyPreview"]!.GetValue<string>().Should().Be("ok");

                // Add user provider
                var createResp = await client.PostAsJsonAsync("/api/providers", new
                {
                    id = "my-custom",
                    label = "My Custom Provider",
                    endpoint = $"{GetBaseUrl(chatStub)}/v1",
                    model = "runtime-chat-model",
                    apiKey = "sk-runtime-secret",
                    apiMode = "chat",
                    note = "Added at runtime",
                    enabled = true,
                    isDefault = true,
                });
                createResp.StatusCode.Should().Be(HttpStatusCode.Created);
                var createRaw = await createResp.Content.ReadAsStringAsync();
                createRaw.Should().NotContain("sk-runtime-secret");
                var createJson = JsonNode.Parse(createRaw)!.AsObject();
                createJson["provider"]!["apiKey"]!.GetValue<string>().Should().Be("••••");
                createJson["provider"]!["isDefault"]!.GetValue<bool>().Should().BeTrue();

                // Duplicate id -> 409 Conflict
                var dupResp = await client.PostAsJsonAsync("/api/providers", new
                {
                    id = "my-custom",
                    label = "Duplicate",
                    endpoint = "http://127.0.0.1:11434/v1",
                    model = "m",
                });
                dupResp.StatusCode.Should().Be(HttpStatusCode.Conflict);

                // Invalid payload -> 400 BadRequest
                var badResp = await client.PostAsJsonAsync("/api/providers", new
                {
                    label = "Missing URL",
                    endpoint = "ftp://invalid",
                    model = "m",
                });
                badResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

                // Update user provider preserving masked API key
                var updateResp = await client.PutAsJsonAsync("/api/providers/my-custom", new
                {
                    label = "My Updated Provider",
                    endpoint = $"{GetBaseUrl(chatStub)}/v1",
                    model = "runtime-chat-model",
                    apiKey = "••••",
                    keepExistingApiKey = true,
                    apiMode = "chat",
                    note = "Updated note",
                    enabled = true,
                });
                updateResp.StatusCode.Should().Be(HttpStatusCode.OK);
                var updateJson = JsonNode.Parse(await updateResp.Content.ReadAsStringAsync())!.AsObject();
                updateJson["provider"]!["label"]!.GetValue<string>().Should().Be("My Updated Provider");
                updateJson["provider"]!["hasApiKey"]!.GetValue<bool>().Should().BeTrue();

                // Test saved provider without sending body (uses preserved key)
                var savedTest = await client.PostAsync("/api/providers/my-custom/test", content: null);
                savedTest.StatusCode.Should().Be(HttpStatusCode.OK);
                JsonNode.Parse(await savedTest.Content.ReadAsStringAsync())!["ok"]!.GetValue<bool>().Should().BeTrue();

                // Seeded provider rejects PUT & DELETE, but accepts PATCH overrides & set-default
                var seededPut = await client.PutAsJsonAsync("/api/providers/seeded-one", new
                {
                    label = "Hack",
                    endpoint = "http://127.0.0.1:11434/v1",
                    model = "m",
                });
                seededPut.StatusCode.Should().Be(HttpStatusCode.BadRequest);

                var seededDelete = await client.DeleteAsync("/api/providers/seeded-one");
                seededDelete.StatusCode.Should().Be(HttpStatusCode.BadRequest);

                var seededPatch = await client.PatchAsJsonAsync("/api/providers/seeded-one", new
                {
                    apiMode = "responses",
                    enabled = true,
                });
                seededPatch.StatusCode.Should().Be(HttpStatusCode.OK);
                JsonNode.Parse(await seededPatch.Content.ReadAsStringAsync())!["provider"]!["apiMode"]!.GetValue<string>()
                    .Should().Be("responses");

                var seededTest = await client.PostAsync("/api/providers/seeded-one/test", content: null);
                seededTest.StatusCode.Should().Be(HttpStatusCode.OK);
                var seededTestJson = JsonNode.Parse(await seededTest.Content.ReadAsStringAsync())!.AsObject();
                seededTestJson["ok"]!.GetValue<bool>().Should().BeTrue();
                seededTestJson["apiMode"]!.GetValue<string>().Should().Be("responses");
            }

            // Config file must exist on disk
            File.Exists(providersPath).Should().BeTrue();

            // Restart host with same PLAYGROUND_PROVIDERS_CONFIG_PATH and verify persistence
            using (var restartedFactory = new MultiProviderFactory(providersPath, settings))
            using (var restartedClient = restartedFactory.CreateClient())
            {
                var modelsJson = JsonNode.Parse(await restartedClient.GetStringAsync("/api/models"))!.AsObject();
                modelsJson["defaultModel"]!.GetValue<string>().Should().Be("my-custom");
                var models = modelsJson["models"]!.AsArray().OfType<JsonObject>().ToDictionary(
                    m => m["id"]!.GetValue<string>(),
                    StringComparer.OrdinalIgnoreCase);

                models["my-custom"]["label"]!.GetValue<string>().Should().Be("My Updated Provider");
                models["seeded-one"]["apiMode"]!.GetValue<string>().Should().Be("responses");

                // Switch default to seeded-one, then delete user provider
                var defaultResp = await restartedClient.PostAsync("/api/providers/seeded-one/default", content: null);
                defaultResp.StatusCode.Should().Be(HttpStatusCode.OK);

                var deleteResp = await restartedClient.DeleteAsync("/api/providers/my-custom");
                deleteResp.StatusCode.Should().Be(HttpStatusCode.OK);

                var afterModels = JsonNode.Parse(await restartedClient.GetStringAsync("/api/models"))!.AsObject();
                afterModels["defaultModel"]!.GetValue<string>().Should().Be("seeded-one");
                afterModels["models"]!.AsArray().OfType<JsonObject>()
                    .Should().NotContain(m => m["id"]!.GetValue<string>() == "my-custom");
            }
        }
        finally
        {
            CleanupDir(tempDir);
        }
    }

    [Theory]
    [InlineData("https://foo.services.ai.azure.com/openai/v1/responses", "https://foo.services.ai.azure.com/openai/v1")]
    [InlineData("https://foo.services.ai.azure.com/openai/v1/responses/", "https://foo.services.ai.azure.com/openai/v1")]
    [InlineData("https://foo.services.ai.azure.com/openai/v1/chat/completions", "https://foo.services.ai.azure.com/openai/v1")]
    [InlineData("https://api.openai.com/v1/", "https://api.openai.com/v1")]
    [InlineData("https://api.openai.com/v1", "https://api.openai.com/v1")]
    [InlineData("http://127.0.0.1:8080/v1/responses?api-version=v1", "http://127.0.0.1:8080/v1?api-version=v1")]
    [InlineData("${CUSTOM_ENDPOINT}/openai/v1/responses", "${CUSTOM_ENDPOINT}/openai/v1/responses")]
    public void NormalizeBaseEndpoint_StripsTrailingOperationSegments(string input, string expected)
    {
        ModelProviderClientFactory.NormalizeBaseEndpoint(input).Should().Be(expected);
    }

    [Fact]
    public async Task FullResponsesUrl_IsNormalizedToBaseEndpointOnTestAndSave()
    {
        var tempDir = CreateTempDir();
        try
        {
            string? capturedPath = null;
            await using var responsesStub = await StartResponsesStubAsync(
                "gpt-5.4",
                "ok",
                (path, _) => capturedPath = path,
                routePattern: "/openai/v1/responses");

            var providersPath = Path.Combine(tempDir, "providers.json");
            using var factory = new MultiProviderFactory(providersPath);
            using var client = factory.CreateClient();

            var rawEndpoint = $"{GetBaseUrl(responsesStub)}/openai/v1/responses";
            var testResp = await client.PostAsJsonAsync("/api/providers/test", new
            {
                endpoint = rawEndpoint,
                model = "gpt-5.4",
                apiKey = "sk-azure-test",
                apiMode = "responses",
            });
            testResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var testJson = JsonNode.Parse(await testResp.Content.ReadAsStringAsync())!.AsObject();
            testJson["ok"]!.GetValue<bool>().Should().BeTrue();
            capturedPath.Should().Be("/openai/v1/responses");

            var saveResp = await client.PostAsJsonAsync("/api/providers", new
            {
                label = "Azure Foundry",
                endpoint = rawEndpoint,
                model = "gpt-5.4",
                apiKey = "sk-azure-test",
                apiMode = "responses",
            });
            saveResp.StatusCode.Should().Be(HttpStatusCode.Created);
            var saveJson = JsonNode.Parse(await saveResp.Content.ReadAsStringAsync())!.AsObject();
            saveJson["provider"]!["endpoint"]!.GetValue<string>()
                .Should().Be($"{GetBaseUrl(responsesStub)}/openai/v1");
        }
        finally
        {
            CleanupDir(tempDir);
        }
    }

    private static async Task<WebApplication> StartChatCompletionsStubAsync(
        string modelName,
        string replyText,
        Action<string?, string>? onRequest = null,
        string? streamReplyText = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        app.MapPost("/v1/chat/completions", async (HttpRequest request, HttpResponse response) =>
        {
            using var reader = new StreamReader(request.Body);
            var rawBody = await reader.ReadToEndAsync();
            onRequest?.Invoke(request.Path.Value, rawBody);

            var payload = JsonNode.Parse(rawBody)?.AsObject();
            var isStream = payload?["stream"]?.GetValue<bool>() == true;
            if (!isStream)
            {
                await Results.Json(new
                {
                    id = "chatcmpl_test_1",
                    @object = "chat.completion",
                    created = 1700000000,
                    model = modelName,
                    choices = new[]
                    {
                        new
                        {
                            index = 0,
                            message = new { role = "assistant", content = replyText },
                            finish_reason = "stop",
                        },
                    },
                }).ExecuteAsync(request.HttpContext);
                return;
            }

            response.ContentType = "text/event-stream";
            var chunkText = streamReplyText ?? replyText;
            var chunk1 = JsonNode.Parse("{}")!.AsObject();
            chunk1["id"] = "chatcmpl_stream_1";
            chunk1["object"] = "chat.completion.chunk";
            chunk1["created"] = 1700000000;
            chunk1["model"] = modelName;
            chunk1["choices"] = new JsonArray(new JsonObject
            {
                ["index"] = 0,
                ["delta"] = new JsonObject { ["role"] = "assistant", ["content"] = chunkText },
                ["finish_reason"] = null,
            });

            var chunk2 = JsonNode.Parse("{}")!.AsObject();
            chunk2["id"] = "chatcmpl_stream_1";
            chunk2["object"] = "chat.completion.chunk";
            chunk2["created"] = 1700000000;
            chunk2["model"] = modelName;
            chunk2["choices"] = new JsonArray(new JsonObject
            {
                ["index"] = 0,
                ["delta"] = new JsonObject(),
                ["finish_reason"] = "stop",
            });

            await response.WriteAsync($"data: {chunk1.ToJsonString()}\n\n");
            await response.WriteAsync($"data: {chunk2.ToJsonString()}\n\n");
            await response.WriteAsync("data: [DONE]\n\n");
            await response.Body.FlushAsync();
        });

        await app.StartAsync();
        return app;
    }

    private static async Task<WebApplication> StartResponsesStubAsync(
        string modelName,
        string replyText,
        Action<string?, string>? onRequest = null,
        string? streamReplyText = null,
        string routePattern = "/v1/responses")
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        app.MapPost(routePattern, async (HttpRequest request, HttpResponse response) =>
        {
            using var reader = new StreamReader(request.Body);
            var rawBody = await reader.ReadToEndAsync();
            onRequest?.Invoke(request.Path.Value, rawBody);

            var payload = JsonNode.Parse(rawBody)?.AsObject();
            var isStream = payload?["stream"]?.GetValue<bool>() == true;
            var activeText = isStream ? (streamReplyText ?? replyText) : replyText;
            var completedResponse = new
            {
                id = "resp_test_1",
                @object = "response",
                created_at = 1700000000,
                status = "completed",
                model = modelName,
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
                                text = activeText,
                                annotations = Array.Empty<object>(),
                            },
                        },
                    },
                },
            };

            if (!isStream)
            {
                await Results.Json(completedResponse).ExecuteAsync(request.HttpContext);
                return;
            }

            response.ContentType = "text/event-stream";

            var evCreated = System.Text.Json.JsonSerializer.Serialize(new
            {
                type = "response.created",
                sequence_number = 0,
                response = new
                {
                    id = "resp_test_1",
                    @object = "response",
                    created_at = 1700000000,
                    status = "in_progress",
                    model = modelName,
                    output = Array.Empty<object>(),
                },
            });
            var evItem = System.Text.Json.JsonSerializer.Serialize(new
            {
                type = "response.output_item.added",
                sequence_number = 1,
                output_index = 0,
                item = new
                {
                    id = "msg_test_1",
                    type = "message",
                    status = "in_progress",
                    role = "assistant",
                    content = Array.Empty<object>(),
                },
            });
            var evPart = System.Text.Json.JsonSerializer.Serialize(new
            {
                type = "response.content_part.added",
                sequence_number = 2,
                item_id = "msg_test_1",
                output_index = 0,
                content_index = 0,
                part = new
                {
                    type = "output_text",
                    text = "",
                    annotations = Array.Empty<object>(),
                },
            });
            var evDelta = System.Text.Json.JsonSerializer.Serialize(new
            {
                type = "response.output_text.delta",
                sequence_number = 3,
                item_id = "msg_test_1",
                output_index = 0,
                content_index = 0,
                delta = activeText,
            });
            var evCompleted = System.Text.Json.JsonSerializer.Serialize(new
            {
                type = "response.completed",
                sequence_number = 4,
                response = completedResponse,
            });

            await response.WriteAsync($"event: response.created\ndata: {evCreated}\n\n");
            await response.WriteAsync($"event: response.output_item.added\ndata: {evItem}\n\n");
            await response.WriteAsync($"event: response.content_part.added\ndata: {evPart}\n\n");
            await response.WriteAsync($"event: response.output_text.delta\ndata: {evDelta}\n\n");
            await response.WriteAsync($"event: response.completed\ndata: {evCompleted}\n\n");
            await response.Body.FlushAsync();
        });

        await app.StartAsync();
        return app;
    }

    private static string GetBaseUrl(WebApplication app) =>
        app.Services
            .GetRequiredService<IServer>()
            .Features
            .Get<IServerAddressesFeature>()!
            .Addresses
            .Single();

    private static async Task<List<JsonObject>> PostRunAsync(HttpClient client, string modelId, string prompt)
    {
        var resp = await client.PostAsJsonAsync("/api/agui/agent/default/run", new
        {
            threadId = $"thread-{Guid.NewGuid():N}",
            runId = $"run-{Guid.NewGuid():N}",
            messages = new[] { new { id = "u1", role = "user", content = prompt } },
            forwardedProps = new
            {
                catalogId = PlaygroundCatalogId,
                format = "express",
                model = modelId,
            },
        });
        return await ParseSseEventsAsync(resp);
    }

    private static async Task<List<JsonObject>> ParseSseEventsAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("text/event-stream");

        var raw = await response.Content.ReadAsStringAsync();
        var events = new List<JsonObject>();
        foreach (var line in raw.Split('\n'))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("data:", StringComparison.Ordinal))
            {
                continue;
            }

            var json = trimmed["data:".Length..].Trim();
            if (json.Length == 0 || json == "[DONE]")
            {
                continue;
            }

            if (JsonNode.Parse(json) is JsonObject obj)
            {
                events.Add(obj);
            }
        }

        return events;
    }

    private static string? FindPipelineStartModel(List<JsonObject> events)
    {
        foreach (var ev in events)
        {
            if (ev["type"]?.GetValue<string>() != "CUSTOM" ||
                ev["name"]?.GetValue<string>() != "a2ui.pipeline")
            {
                continue;
            }

            var value = ev["value"]?.AsObject();
            if (value?["stage"]?.GetValue<string>() == "run:start")
            {
                return value["model"]?.GetValue<string>();
            }
        }

        return null;
    }

    private static string CreateTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"a2ui-provider-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void CleanupDir(string dir)
    {
        try
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
        catch
        {
            // Ignore temp cleanup errors on Windows.
        }
    }
}
