using Aspire.Hosting.JavaScript;

var builder = DistributedApplication.CreateBuilder(args);

var repoRoot = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", ".."));
var frontendPath = Path.Combine(repoRoot, "CopilotKit", "examples", "showcases", "a2ui-playground");

if (!File.Exists(Path.Combine(frontendPath, "package.json")))
{
    throw new DirectoryNotFoundException(
        $"CopilotKit A2UI Playground submodule files were not found at '{frontendPath}'. " +
        "Initialize the sparse-checked-out submodule from the repository root first: " +
        "./scripts/Update-CopilotKitSubmodule.ps1 -SkipRemoteUpdate");
}

// Unmodified CopilotKit Next.js Playground frontend managed via pnpm.
// Uses `pnpm exec next dev --port <port>` rather than `pnpm run dev` so Next.js binds Aspire's
// allocated port and does not trigger `predev` (`catalog:export`) inside the CopilotKit submodule.
var playgroundFrontend = builder
    .AddJavaScriptApp("playground-frontend", frontendPath, runScriptName: "dev")
    .WithPnpm(install: true, installArgs: ["--frozen-lockfile"])
    .WithHttpEndpoint(env: "PORT")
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

// A2UI Playground .NET backend (MAF AG-UI + CopilotKit Runtime v2 + YARP reverse proxy).
var playground = builder
    .AddProject<Projects.A2uiPlayground_Sample>("playground")
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithEnvironment("PLAYGROUND_FRONTEND_URL", frontendHttpEndpoint)
    .WithEnvironment("OPENAI_ENDPOINT", openAiEndpoint)
    .WithEnvironment("OPENAI_MODEL", openAiModel)
    .WithEnvironment("OPENAI_API_KEY", openAiApiKey)
    .WithUrlForEndpoint("http", url => url.DisplayText = "A2UI Playground")
    .WaitFor(playgroundFrontend);

// Forward optional Playground/OTel overrides from AppHost configuration, user secrets,
// or the launching shell environment without prompting when unset.
string[] optionalEnvVars =
[
    "PLAYGROUND_CATALOG_PATH",
    "OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT",
];

foreach (var name in optionalEnvVars)
{
    var value = builder.Configuration[name] ?? Environment.GetEnvironmentVariable(name);
    if (!string.IsNullOrWhiteSpace(value))
    {
        playground.WithEnvironment(name, value);
    }
}

builder.Build().Run();
