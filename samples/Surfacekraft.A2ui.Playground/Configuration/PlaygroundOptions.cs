
namespace Surfacekraft.A2ui.Playground.Configuration;

public sealed class PlaygroundOptions
{
    private static readonly string[] RelativeStaticOutSegments = ["samples", "Surfacekraft.A2ui.Playground", "ClientApp", "out"];

    public static bool IsReleaseBuild =>
#if DEBUG
        false;
#else
        true;
#endif

    public string? OpenAiEndpoint { get; set; }
    public string? OpenAiModel { get; set; }
    public string? OpenAiApiKey { get; set; }
    public OpenAiApiMode OpenAiApiMode { get; set; } = OpenAiApiMode.Chat;
    public string FrontendUrl { get; set; } = "http://localhost:3100";
    public bool HasExplicitFrontendUrl { get; set; }
    public PlaygroundFrontendMode FrontendMode { get; set; } = PlaygroundFrontendMode.Auto;
    public string? StaticPath { get; set; }
    public string? CatalogPath { get; set; }
    public string? AspireDashboardUrl { get; set; }
    public CodeAnalyzerOptions CodeAnalyzer { get; set; } = new();
    public McpAppsDemoOptions McpAppsDemo { get; set; } = new();
    public McpOptions Mcp { get; set; } = new();
    public ModelProvidersOptions Providers { get; set; } = new();

    public bool IsModelConfigured =>
        !string.IsNullOrWhiteSpace(OpenAiEndpoint) &&
        !string.IsNullOrWhiteSpace(OpenAiModel) &&
        !string.IsNullOrWhiteSpace(OpenAiApiKey);

    public string EffectiveModelName =>
        string.IsNullOrWhiteSpace(OpenAiModel) ? "unconfigured" : OpenAiModel.Trim();

    public string? EndpointDisplay =>
        Uri.TryCreate(OpenAiEndpoint, UriKind.Absolute, out var uri)
            ? (uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}")
            : null;

    public string? BuildAspireTraceUrl(string? traceId)
    {
        if (string.IsNullOrWhiteSpace(traceId))
        {
            return null;
        }

        var baseUrl = NormalizeHttpBaseUrl(AspireDashboardUrl);
        return baseUrl is null
            ? null
            : $"{baseUrl}/traces/detail/{Uri.EscapeDataString(traceId.Trim())}";
    }

    public bool ShouldUseStaticFrontend(IHostEnvironment environment, out string? staticRootPath)
    {
        staticRootPath = ResolveStaticRootPath(environment.ContentRootPath);

        // The Next.js proxy is a development convenience only. Release and other
        // non-development environments must serve the pre-built export instead.
        if (!environment.IsDevelopment())
        {
            return true;
        }

        return FrontendMode switch
        {
            PlaygroundFrontendMode.Static => true,
            PlaygroundFrontendMode.Proxy => false,
            _ => !HasExplicitFrontendUrl &&
                 (!string.IsNullOrWhiteSpace(StaticPath) || !environment.IsDevelopment() || IsReleaseBuild) &&
                 staticRootPath is not null,
        };
    }

    public string? ResolveStaticRootPath(string contentRootPath)
    {
        if (!string.IsNullOrWhiteSpace(StaticPath))
        {
            var resolved = Path.IsPathRooted(StaticPath)
                ? Path.GetFullPath(StaticPath)
                : Path.GetFullPath(Path.Combine(contentRootPath, StaticPath));
            return Directory.Exists(resolved) ? resolved : null;
        }

        var wwwroot = Path.GetFullPath(Path.Combine(contentRootPath, "wwwroot"));
        if (File.Exists(Path.Combine(wwwroot, "index.html")))
        {
            return wwwroot;
        }

        var clientAppOut = Path.GetFullPath(Path.Combine(contentRootPath, "ClientApp", "out"));
        if (File.Exists(Path.Combine(clientAppOut, "index.html")))
        {
            return clientAppOut;
        }

        foreach (var startDir in new[] { contentRootPath, AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            if (string.IsNullOrWhiteSpace(startDir))
            {
                continue;
            }

            var current = new DirectoryInfo(startDir);
            while (current is not null)
            {
                var candidateDir = Path.Combine([current.FullName, .. RelativeStaticOutSegments]);
                if (File.Exists(Path.Combine(candidateDir, "index.html")))
                {
                    return candidateDir;
                }

                current = current.Parent;
            }
        }

        return null;
    }

    public static PlaygroundOptions FromConfiguration(IConfiguration configuration)
    {
        var configuredFrontendUrl = FirstNonEmpty(
            configuration["PLAYGROUND_FRONTEND_URL"],
            Environment.GetEnvironmentVariable("PLAYGROUND_FRONTEND_URL"));
        var configuredMode = FirstNonEmpty(
            configuration["PLAYGROUND_FRONTEND_MODE"],
            Environment.GetEnvironmentVariable("PLAYGROUND_FRONTEND_MODE"));

        return new PlaygroundOptions
        {
            OpenAiEndpoint = FirstNonEmpty(configuration["OPENAI_ENDPOINT"], Environment.GetEnvironmentVariable("OPENAI_ENDPOINT")),
            OpenAiModel = FirstNonEmpty(configuration["OPENAI_MODEL"], Environment.GetEnvironmentVariable("OPENAI_MODEL")),
            OpenAiApiKey = FirstNonEmpty(configuration["OPENAI_API_KEY"], Environment.GetEnvironmentVariable("OPENAI_API_KEY")),
            OpenAiApiMode = ParseOpenAiApiMode(
                FirstNonEmpty(configuration["OPENAI_API_MODE"], Environment.GetEnvironmentVariable("OPENAI_API_MODE"))),
            FrontendUrl = configuredFrontendUrl ?? "http://localhost:3100",
            HasExplicitFrontendUrl = configuredFrontendUrl is not null,
            FrontendMode = ParseFrontendMode(configuredMode),
            StaticPath = FirstNonEmpty(
                configuration["PLAYGROUND_STATIC_PATH"],
                Environment.GetEnvironmentVariable("PLAYGROUND_STATIC_PATH")),
            CatalogPath = FirstNonEmpty(
                configuration["PLAYGROUND_CATALOG_PATH"],
                Environment.GetEnvironmentVariable("PLAYGROUND_CATALOG_PATH")),
            AspireDashboardUrl = NormalizeHttpBaseUrl(FirstNonEmpty(
                configuration["PLAYGROUND_ASPIRE_DASHBOARD_URL"],
                Environment.GetEnvironmentVariable("PLAYGROUND_ASPIRE_DASHBOARD_URL"),
                configuration["ASPIRE_DASHBOARD_URL"],
                Environment.GetEnvironmentVariable("ASPIRE_DASHBOARD_URL"))),
            CodeAnalyzer = new CodeAnalyzerOptions
            {
                Enabled = ParseBool(
                    FirstNonEmpty(configuration["CODE_ANALYZER_ENABLED"], Environment.GetEnvironmentVariable("CODE_ANALYZER_ENABLED")),
                    defaultValue: true),
                McpCommand = FirstNonEmpty(
                    configuration["CODE_ANALYZER_MCP_COMMAND"],
                    Environment.GetEnvironmentVariable("CODE_ANALYZER_MCP_COMMAND")),
                SolutionPath = FirstNonEmpty(
                    configuration["CODE_ANALYZER_SOLUTION_PATH"],
                    Environment.GetEnvironmentVariable("CODE_ANALYZER_SOLUTION_PATH")),
                CatalogPath = FirstNonEmpty(
                    configuration["CODE_ANALYZER_CATALOG_PATH"],
                    Environment.GetEnvironmentVariable("CODE_ANALYZER_CATALOG_PATH")),
                NoWatch = ParseBool(
                    FirstNonEmpty(configuration["CODE_ANALYZER_NO_WATCH"], Environment.GetEnvironmentVariable("CODE_ANALYZER_NO_WATCH")),
                    defaultValue: false),
            },
            McpAppsDemo = new McpAppsDemoOptions
            {
                Enabled = ParseBool(
                    FirstNonEmpty(
                        configuration["MCP_APPS_DEMO_ENABLED"],
                        Environment.GetEnvironmentVariable("MCP_APPS_DEMO_ENABLED"),
                        configuration["Mcp:DemoServer:Enabled"]),
                    defaultValue: true),
            },
            Mcp = BuildMcpOptions(configuration),
            Providers = BuildModelProvidersOptions(configuration),
        };
    }

    private static McpOptions BuildMcpOptions(IConfiguration configuration)
    {
        var seeded = new List<SeededMcpServerOptions>();
        configuration.GetSection("Mcp:Servers").Bind(seeded);

        return new McpOptions
        {
            ConfigPath = FirstNonEmpty(
                configuration["PLAYGROUND_MCP_CONFIG_PATH"],
                Environment.GetEnvironmentVariable("PLAYGROUND_MCP_CONFIG_PATH"),
                configuration["Mcp:ConfigPath"]),
            AllowStdio = ParseBool(
                FirstNonEmpty(
                    configuration["PLAYGROUND_MCP_ALLOW_STDIO"],
                    Environment.GetEnvironmentVariable("PLAYGROUND_MCP_ALLOW_STDIO"),
                    configuration["Mcp:AllowStdio"]),
                defaultValue: true),
            ConnectTimeoutSeconds = ParsePositiveInt(
                FirstNonEmpty(
                    configuration["PLAYGROUND_MCP_CONNECT_TIMEOUT_SECONDS"],
                    Environment.GetEnvironmentVariable("PLAYGROUND_MCP_CONNECT_TIMEOUT_SECONDS"),
                    configuration["Mcp:ConnectTimeoutSeconds"]),
                defaultValue: McpOptions.DefaultConnectTimeoutSeconds),
            ToolTimeoutSeconds = ParsePositiveInt(
                FirstNonEmpty(
                    configuration["PLAYGROUND_MCP_TOOL_TIMEOUT_SECONDS"],
                    Environment.GetEnvironmentVariable("PLAYGROUND_MCP_TOOL_TIMEOUT_SECONDS"),
                    configuration["Mcp:ToolTimeoutSeconds"]),
                defaultValue: McpOptions.DefaultToolTimeoutSeconds),
            Servers = seeded,
        };
    }

    private static ModelProvidersOptions BuildModelProvidersOptions(IConfiguration configuration)
    {
        var profiles = new List<SeededModelProviderOptions>();
        configuration.GetSection("Providers:Profiles").Bind(profiles);
        if (profiles.Count == 0)
        {
            configuration.GetSection("Models:Profiles").Bind(profiles);
        }

        return new ModelProvidersOptions
        {
            ConfigPath = FirstNonEmpty(
                configuration["PLAYGROUND_PROVIDERS_CONFIG_PATH"],
                Environment.GetEnvironmentVariable("PLAYGROUND_PROVIDERS_CONFIG_PATH"),
                configuration["Providers:ConfigPath"]),
            DefaultProviderId = FirstNonEmpty(
                configuration["PLAYGROUND_DEFAULT_PROVIDER_ID"],
                Environment.GetEnvironmentVariable("PLAYGROUND_DEFAULT_PROVIDER_ID"),
                configuration["Providers:DefaultProviderId"],
                configuration["Models:DefaultModel"]),
            Profiles = profiles,
        };
    }

    private static int ParsePositiveInt(string? value, int defaultValue)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        return int.TryParse(value.Trim(), out var parsed) && parsed > 0
            ? parsed
            : defaultValue;
    }

    private static bool ParseBool(string? value, bool defaultValue)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        return value.Trim().ToLowerInvariant() switch
        {
            "1" or "true" or "yes" or "on" => true,
            "0" or "false" or "no" or "off" => false,
            _ => defaultValue,
        };
    }

    public static bool TryParseOpenAiApiMode(string? value, out OpenAiApiMode mode)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            mode = OpenAiApiMode.Chat;
            return true;
        }

        switch (value.Trim().ToLowerInvariant())
        {
            case "chat" or "chatcompletions" or "chat-completions" or "chat_completions":
                mode = OpenAiApiMode.Chat;
                return true;
            case "responses" or "response":
                mode = OpenAiApiMode.Responses;
                return true;
            default:
                mode = OpenAiApiMode.Chat;
                return false;
        }
    }

    private static OpenAiApiMode ParseOpenAiApiMode(string? value)
    {
        if (TryParseOpenAiApiMode(value, out var mode))
        {
            return mode;
        }

        throw new InvalidOperationException(
            $"Invalid OPENAI_API_MODE '{value}'. Expected 'chat' or 'responses'.");
    }

    private static PlaygroundFrontendMode ParseFrontendMode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return PlaygroundFrontendMode.Auto;
        }

        return value.Trim().ToLowerInvariant() switch
        {
            "auto" => PlaygroundFrontendMode.Auto,
            "proxy" => PlaygroundFrontendMode.Proxy,
            "static" => PlaygroundFrontendMode.Static,
            _ => throw new InvalidOperationException(
                $"Invalid PLAYGROUND_FRONTEND_MODE '{value}'. Expected 'auto', 'proxy', or 'static'."),
        };
    }

    private static string? NormalizeHttpBaseUrl(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if ((uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(uri.Host))
        {
            return null;
        }

        return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
    }

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
}
