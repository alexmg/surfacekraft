using Surfacekraft.A2ui.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

var repoRoot = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", ".."));
var frontendPath = Path.Combine(repoRoot, "samples", "Surfacekraft.A2ui.Playground", "ClientApp");

if (!File.Exists(Path.Combine(frontendPath, "package.json")))
{
    throw new DirectoryNotFoundException(
        $"A2UI Playground frontend files were not found at '{frontendPath}'.");
}

// Playground Next.js frontend managed via pnpm.
// Uses `pnpm exec next dev --port <port>` rather than `pnpm run dev` so Next.js binds Aspire's
// allocated port directly. Keep its URL out of the dashboard summary table so only the proxied
// `playground` entry point is shown as the clickable link.
var playgroundFrontend = builder
    .AddJavaScriptApp("playground-frontend", frontendPath, runScriptName: "dev")
    .WithPnpm(install: true, installArgs: ["--frozen-lockfile"])
    .WithHttpEndpoint(env: "PORT")
    .WithUrlForEndpoint("http", url =>
    {
        url.DisplayText = "Next.js Dev Server (internal)";
        url.DisplayLocation = UrlDisplayLocation.DetailsOnly;
    })
    .WithEnvironment("TERM", "dumb");

var frontendHttpEndpoint = playgroundFrontend.GetEndpoint("http");
playgroundFrontend.WithArgs(ctx =>
{
    ctx.Args.Clear();
    ctx.Args.Add("exec");
    ctx.Args.Add("next");
    ctx.Args.Add("dev");
    ctx.Args.Add("--port");
    ctx.Args.Add(frontendHttpEndpoint.Property(EndpointProperty.TargetPort));
});

// OpenAI-compatible model settings exposed as Aspire parameters backed by their standard
// configuration keys (environment variables, AppHost user secrets, or the Aspire Dashboard
// interactive prompt with "Save to user secrets" — keeping API keys out of launchSettings.json).
var openAiEndpoint = builder
    .AddParameterFromConfiguration("openai-endpoint", "OPENAI_ENDPOINT")
    .WithDescription("OpenAI-compatible API base URL (for example, `https://api.openai.com/v1`).", enableMarkdown: true)
    .WithCustomInput(p => new()
    {
        Name = p.Name,
        InputType = InputType.Text,
        Label = "OpenAI Endpoint",
        Placeholder = "https://api.openai.com/v1",
        Description = p.Description,
        EnableDescriptionMarkdown = p.EnableDescriptionMarkdown,
        Required = true,
    });

var openAiModel = builder
    .AddParameterFromConfiguration("openai-model", "OPENAI_MODEL")
    .WithDescription("Model identifier served by the endpoint (for example, `gpt-4o`).", enableMarkdown: true)
    .WithCustomInput(p => new()
    {
        Name = p.Name,
        InputType = InputType.Text,
        Label = "OpenAI Model",
        Placeholder = "gpt-4o",
        Description = p.Description,
        EnableDescriptionMarkdown = p.EnableDescriptionMarkdown,
        Required = true,
    });

var openAiApiKey = builder
    .AddParameterFromConfiguration("openai-api-key", "OPENAI_API_KEY", secret: true)
    .WithDescription("API key for the OpenAI-compatible endpoint. Check **Save to user secrets** to store it locally outside source control.", enableMarkdown: true)
    .WithCustomInput(p => new()
    {
        Name = p.Name,
        InputType = InputType.SecretText,
        Label = "OpenAI API Key",
        Placeholder = "sk-...",
        Description = p.Description,
        EnableDescriptionMarkdown = p.EnableDescriptionMarkdown,
        Required = true,
    });

// A2UI Playground .NET backend (MAF AG-UI + CopilotKit Runtime v2 + development-only YARP proxy).
var playground = builder
    .AddDotnetProject("playground", @"..\Surfacekraft.A2ui.Playground\Surfacekraft.A2ui.Playground.csproj")
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithEnvironment("PLAYGROUND_FRONTEND_URL", frontendHttpEndpoint)
    .WithEnvironment("OPENAI_ENDPOINT", openAiEndpoint)
    .WithEnvironment("OPENAI_MODEL", openAiModel)
    .WithEnvironment("OPENAI_API_KEY", openAiApiKey)
    .WithUrlForEndpoint("http", url => url.DisplayText = "A2UI Playground")
    .WithAutoOpenBrowser()
    .WaitFor(playgroundFrontend);

// Forward optional Playground/OTel overrides from AppHost configuration, user secrets,
// or the launching shell environment without prompting when unset.
string[] optionalEnvVars =
[
    "OPENAI_API_MODE",
    "PLAYGROUND_DEFAULT_PROVIDER_ID",
    "PLAYGROUND_PROVIDERS_CONFIG_PATH",
    "PLAYGROUND_CATALOG_PATH",
    "MCP_APPS_DEMO_ENABLED",
    "OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT",
    "PLAYGROUND_ASPIRE_DASHBOARD_URL",
    "ASPIRE_DASHBOARD_URL",
];

var hasDashboardUrl = false;
foreach (var name in optionalEnvVars)
{
    var value = builder.Configuration[name] ?? Environment.GetEnvironmentVariable(name);
    if (!string.IsNullOrWhiteSpace(value))
    {
        playground.WithEnvironment(name, value);
        if (name is "ASPIRE_DASHBOARD_URL" or "PLAYGROUND_ASPIRE_DASHBOARD_URL")
        {
            hasDashboardUrl = true;
        }
    }
}

if (!hasDashboardUrl &&
    ResolveDashboardUrl(builder.Configuration["ASPNETCORE_URLS"] ?? Environment.GetEnvironmentVariable("ASPNETCORE_URLS")) is { } dashboardUrl)
{
    playground.WithEnvironment("ASPIRE_DASHBOARD_URL", dashboardUrl);
}

builder.Build().Run();

static string? ResolveDashboardUrl(string? aspNetCoreUrls)
{
    if (string.IsNullOrWhiteSpace(aspNetCoreUrls))
    {
        return null;
    }

    string? fallbackHttp = null;
    foreach (var candidate in aspNetCoreUrls.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        var normalized = candidate
            .Replace("://+:", "://localhost:", StringComparison.Ordinal)
            .Replace("://*:", "://localhost:", StringComparison.Ordinal)
            .Replace("://0.0.0.0:", "://localhost:", StringComparison.Ordinal);

        if (!Uri.TryCreate(normalized, UriKind.Absolute, out var uri))
        {
            continue;
        }

        if (uri.Scheme == Uri.UriSchemeHttps)
        {
            return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        }

        if (uri.Scheme == Uri.UriSchemeHttp && fallbackHttp is null)
        {
            fallbackHttp = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        }
    }

    return fallbackHttp;
}
