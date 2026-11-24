namespace A2uiPlayground.Sample;

public sealed class PlaygroundOptions
{
    public string? OpenAiEndpoint { get; set; }
    public string? OpenAiModel { get; set; }
    public string? OpenAiApiKey { get; set; }
    public string FrontendUrl { get; set; } = "http://localhost:3100";
    public string? CatalogPath { get; set; }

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

    public static PlaygroundOptions FromConfiguration(IConfiguration configuration) => new()
    {
        OpenAiEndpoint = FirstNonEmpty(configuration["OPENAI_ENDPOINT"], Environment.GetEnvironmentVariable("OPENAI_ENDPOINT")),
        OpenAiModel = FirstNonEmpty(configuration["OPENAI_MODEL"], Environment.GetEnvironmentVariable("OPENAI_MODEL")),
        OpenAiApiKey = FirstNonEmpty(configuration["OPENAI_API_KEY"], Environment.GetEnvironmentVariable("OPENAI_API_KEY")),
        FrontendUrl = FirstNonEmpty(
            configuration["PLAYGROUND_FRONTEND_URL"],
            Environment.GetEnvironmentVariable("PLAYGROUND_FRONTEND_URL")) ?? "http://localhost:3100",
        CatalogPath = FirstNonEmpty(
            configuration["PLAYGROUND_CATALOG_PATH"],
            Environment.GetEnvironmentVariable("PLAYGROUND_CATALOG_PATH")),
    };

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
}
