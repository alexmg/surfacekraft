using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;
using Aspire.Hosting.JavaScript;
using Aspire.Hosting.Testing;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Surfacekraft.A2ui.Playground.Tests;

public sealed class AspireAppHostTests
{
    private static async Task<DistributedApplication> BuildAppForModelInspectionAsync(params string[] args)
    {
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Surfacekraft_A2ui_AppHost>(args);

        // These tests inspect DistributedApplicationModel without starting resources or DCP.
        // Removing hosted services prevents AppHost's Program.Main Run() from starting DcpHost
        // (and `dcp info`) only to cancel it during immediate disposal.
        for (var i = appHost.Services.Count - 1; i >= 0; i--)
        {
            if (appHost.Services[i].ServiceType == typeof(IHostedService))
            {
                appHost.Services.RemoveAt(i);
            }
        }

        return await appHost.BuildAsync();
    }

    [Fact]
    public async Task AppHost_ConfiguresPlaygroundBackendAndForkedFrontendResources()
    {
        await using var app = await BuildAppForModelInspectionAsync(
            "OPENAI_ENDPOINT=https://example.invalid/v1",
            "OPENAI_MODEL=gpt-test",
            "OPENAI_API_KEY=test-secret");
        var model = app.Services.GetRequiredService<DistributedApplicationModel>();

        var frontend = model.Resources.OfType<JavaScriptAppResource>()
            .Should().ContainSingle(r => r.Name == "playground-frontend").Subject;

        frontend.WorkingDirectory.Replace('\\', '/')
            .Should().EndWith("samples/Surfacekraft.A2ui.Playground/ClientApp");

        // Verify pnpm installer child resource is wired by WithPnpm()
        model.Resources.Should().Contain(r => r.Name == "playground-frontend-installer");

        // Verify frontend exposes an HTTP endpoint and runs `pnpm exec next dev --port <targetPort>`.
        frontend.Annotations.OfType<EndpointAnnotation>()
            .Should().Contain(e => e.Name == "http");

        var argsContext = new CommandLineArgsCallbackContext([], frontend);
        foreach (var callback in frontend.Annotations.OfType<CommandLineArgsCallbackAnnotation>())
        {
            await callback.Callback(argsContext);
        }

        argsContext.Args.Take(4).Should().Equal("exec", "next", "dev", "--port");
        argsContext.Args.Should().HaveCount(5);

        // Verify backend project resource wiring
        var backend = model.Resources.OfType<DotnetProjectResource>()
            .Should().ContainSingle(r => r.Name == "playground").Subject;

        backend.Annotations.OfType<WaitAnnotation>()
            .Should().Contain(w => ReferenceEquals(w.Resource, frontend));

        backend.Annotations.OfType<HealthCheckAnnotation>()
            .Should().NotBeEmpty();

        var openAiEndpoint = model.Resources.OfType<ParameterResource>()
            .Should().ContainSingle(r => r.Name == "openai-endpoint").Subject;
        var openAiModel = model.Resources.OfType<ParameterResource>()
            .Should().ContainSingle(r => r.Name == "openai-model").Subject;
        var openAiApiKey = model.Resources.OfType<ParameterResource>()
            .Should().ContainSingle(r => r.Name == "openai-api-key").Subject;

        openAiEndpoint.Secret.Should().BeFalse();
        openAiModel.Secret.Should().BeFalse();
        openAiApiKey.Secret.Should().BeTrue();

        var endpointInput = openAiEndpoint.Annotations.OfType<InputGeneratorAnnotation>().Should().ContainSingle().Subject
            .InputGenerator(openAiEndpoint);
        endpointInput.InputType.Should().Be(InputType.Text);
        endpointInput.Required.Should().BeTrue();

        var modelInput = openAiModel.Annotations.OfType<InputGeneratorAnnotation>().Should().ContainSingle().Subject
            .InputGenerator(openAiModel);
        modelInput.InputType.Should().Be(InputType.Text);
        modelInput.Required.Should().BeTrue();

        var apiKeyInput = openAiApiKey.Annotations.OfType<InputGeneratorAnnotation>().Should().ContainSingle().Subject
            .InputGenerator(openAiApiKey);
        apiKeyInput.InputType.Should().Be(InputType.SecretText);
        apiKeyInput.Required.Should().BeTrue();

        var envVars = new Dictionary<string, object>();
        var envContext = new EnvironmentCallbackContext(new DistributedApplicationExecutionContext(DistributedApplicationOperation.Run), envVars);
        foreach (var callback in backend.Annotations.OfType<EnvironmentCallbackAnnotation>())
        {
            await callback.Callback(envContext);
        }

        envVars.Should().ContainKey("PLAYGROUND_FRONTEND_URL");
        envVars["OPENAI_ENDPOINT"].Should().BeSameAs(openAiEndpoint);
        envVars["OPENAI_MODEL"].Should().BeSameAs(openAiModel);
        envVars["OPENAI_API_KEY"].Should().BeSameAs(openAiApiKey);

        (await openAiEndpoint.GetValueAsync(CancellationToken.None)).Should().Be("https://example.invalid/v1");
        (await openAiModel.GetValueAsync(CancellationToken.None)).Should().Be("gpt-test");
        (await openAiApiKey.GetValueAsync(CancellationToken.None)).Should().Be("test-secret");
    }

    [Fact]
    public async Task AppHost_BuildsCleanlyWhenOpenAiParametersAreUnset_ForDashboardPrompting()
    {
        await using var app = await BuildAppForModelInspectionAsync();
        var model = app.Services.GetRequiredService<DistributedApplicationModel>();

        var parameters = model.Resources.OfType<ParameterResource>().ToDictionary(r => r.Name);
        parameters.Keys.Should().Contain(["openai-endpoint", "openai-model", "openai-api-key"]);
        parameters["openai-api-key"].Secret.Should().BeTrue();
        parameters["openai-api-key"].Description.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("ASPIRE_DASHBOARD_URL=http://localhost:15100", "http://localhost:15100")]
    [InlineData("ASPNETCORE_URLS=https://localhost:17100;http://localhost:15100", "https://localhost:17100")]
    public async Task AppHost_ForwardsAspireDashboardUrlToPlayground(string arg, string expectedDashboardUrl)
    {
        await using var app = await BuildAppForModelInspectionAsync(
            "OPENAI_ENDPOINT=https://example.invalid/v1",
            "OPENAI_MODEL=gpt-test",
            "OPENAI_API_KEY=test-secret",
            arg);
        var model = app.Services.GetRequiredService<DistributedApplicationModel>();
        var backend = model.Resources.OfType<DotnetProjectResource>()
            .Should().ContainSingle(r => r.Name == "playground").Subject;

        var envVars = new Dictionary<string, object>();
        var envContext = new EnvironmentCallbackContext(new DistributedApplicationExecutionContext(DistributedApplicationOperation.Run), envVars);
        foreach (var callback in backend.Annotations.OfType<EnvironmentCallbackAnnotation>())
        {
            await callback.Callback(envContext);
        }

        envVars.Should().ContainKey("ASPIRE_DASHBOARD_URL");
        envVars["ASPIRE_DASHBOARD_URL"].Should().Be(expectedDashboardUrl);
    }

    [Fact]
    public async Task AppHost_ForwardsOpenAiApiModeToPlayground_WhenSet()
    {
        await using var app = await BuildAppForModelInspectionAsync(
            "OPENAI_ENDPOINT=https://example.invalid/v1",
            "OPENAI_MODEL=gpt-test",
            "OPENAI_API_KEY=test-secret",
            "OPENAI_API_MODE=responses");
        var model = app.Services.GetRequiredService<DistributedApplicationModel>();
        var backend = model.Resources.OfType<DotnetProjectResource>()
            .Should().ContainSingle(r => r.Name == "playground").Subject;

        var envVars = new Dictionary<string, object>();
        var envContext = new EnvironmentCallbackContext(new DistributedApplicationExecutionContext(DistributedApplicationOperation.Run), envVars);
        foreach (var callback in backend.Annotations.OfType<EnvironmentCallbackAnnotation>())
        {
            await callback.Callback(envContext);
        }

        envVars.Should().ContainKey("OPENAI_API_MODE");
        envVars["OPENAI_API_MODE"].Should().Be("responses");
    }

    [Fact]
    public async Task AppHost_ShowsOnlyProxiedPlaygroundUrlInDashboardSummary()
    {
        await using var app = await BuildAppForModelInspectionAsync(
            "OPENAI_ENDPOINT=https://example.invalid/v1",
            "OPENAI_MODEL=gpt-test",
            "OPENAI_API_KEY=test-secret");
        var model = app.Services.GetRequiredService<DistributedApplicationModel>();
        var executionContext = new DistributedApplicationExecutionContext(DistributedApplicationOperation.Run);

        var frontend = model.Resources.OfType<JavaScriptAppResource>()
            .Should().ContainSingle(r => r.Name == "playground-frontend").Subject;
        var frontendEndpoint = frontend.GetEndpoint("http");
        var frontendUrls = new List<ResourceUrlAnnotation>
        {
            new() { Url = "http://localhost:3100", Endpoint = frontendEndpoint },
        };
        var frontendUrlsContext = new ResourceUrlsCallbackContext(executionContext, frontend, frontendUrls, CancellationToken.None);
        foreach (var callback in frontend.Annotations.OfType<ResourceUrlsCallbackAnnotation>())
        {
            await callback.Callback(frontendUrlsContext);
        }

        frontendUrls.Should().ContainSingle()
            .Which.Should().Match<ResourceUrlAnnotation>(u =>
                u.DisplayText == "Next.js Dev Server (internal)" &&
                u.DisplayLocation == UrlDisplayLocation.DetailsOnly);

        var backend = model.Resources.OfType<DotnetProjectResource>()
            .Should().ContainSingle(r => r.Name == "playground").Subject;
        var backendEndpoint = backend.GetEndpoint("http");
        var backendUrls = new List<ResourceUrlAnnotation>
        {
            new() { Url = "http://localhost:5100", Endpoint = backendEndpoint },
        };
        var backendUrlsContext = new ResourceUrlsCallbackContext(executionContext, backend, backendUrls, CancellationToken.None);
        foreach (var callback in backend.Annotations.OfType<ResourceUrlsCallbackAnnotation>())
        {
            await callback.Callback(backendUrlsContext);
        }

        backendUrls.Should().ContainSingle()
            .Which.Should().Match<ResourceUrlAnnotation>(u =>
                u.DisplayText == "A2UI Playground" &&
                u.DisplayLocation == UrlDisplayLocation.SummaryAndDetails);
    }
}
