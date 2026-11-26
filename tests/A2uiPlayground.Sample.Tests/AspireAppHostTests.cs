using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.JavaScript;
using Aspire.Hosting.Testing;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace A2uiPlayground.Sample.Tests;

public sealed class AspireAppHostTests
{
    [Fact]
    public async Task AppHost_ConfiguresPlaygroundBackendAndForkedFrontendResources()
    {
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.A2UI_AppHost>([
            "OPENAI_ENDPOINT=https://example.invalid/v1",
            "OPENAI_MODEL=gpt-test",
            "OPENAI_API_KEY=test-secret",
        ]);

        await using var app = await appHost.BuildAsync();
        var model = app.Services.GetRequiredService<DistributedApplicationModel>();

        var frontend = model.Resources.OfType<JavaScriptAppResource>()
            .Should().ContainSingle(r => r.Name == "playground-frontend").Subject;

        frontend.WorkingDirectory.Replace('\\', '/')
            .Should().EndWith("samples/A2UI.Playground/ClientApp");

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
        var backend = model.Resources.OfType<ProjectResource>()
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
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.A2UI_AppHost>();

        await using var app = await appHost.BuildAsync();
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
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.A2UI_AppHost>([
            "OPENAI_ENDPOINT=https://example.invalid/v1",
            "OPENAI_MODEL=gpt-test",
            "OPENAI_API_KEY=test-secret",
            arg,
        ]);

        await using var app = await appHost.BuildAsync();
        var model = app.Services.GetRequiredService<DistributedApplicationModel>();
        var backend = model.Resources.OfType<ProjectResource>()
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
}
