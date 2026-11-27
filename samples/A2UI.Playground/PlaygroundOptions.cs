namespace A2uiPlayground.Sample;

public enum PlaygroundFrontendMode
{
    Auto,
    Proxy,
    Static,
}

public sealed class PlaygroundOptions
{
    private static readonly string[] RelativeStaticOutSegments = ["samples", "A2UI.Playground", "ClientApp", "out"];

    public static bool IsReleaseBuild =>
#if DEBUG
        false;
#else
        true;
#endif

    public string? OpenAiEndpoint { get; set; }
    public string? OpenAiModel { get; set; }
    public string? OpenAiApiKey { get; set; }
    public string FrontendUrl { get; set; } = "http://localhost:3100";
    public bool HasExplicitFrontendUrl { get; set; }
    public PlaygroundFrontendMode FrontendMode { get; set; } = PlaygroundFrontendMode.Auto;
    public string? StaticPath { get; set; }
    public string? CatalogPath { get; set; }
    public string? AspireDashboardUrl { get; set; }
    public CodeAnalyzerOptions CodeAnalyzer { get; set; } = new();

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
        };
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

public sealed class CodeAnalyzerOptions
{
    public bool Enabled { get; set; } = true;
    public string? McpCommand { get; set; }
    public string? SolutionPath { get; set; }
    public string? CatalogPath { get; set; }
    public bool NoWatch { get; set; }
}
