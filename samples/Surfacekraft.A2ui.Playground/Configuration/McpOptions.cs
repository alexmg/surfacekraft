namespace Surfacekraft.A2ui.Playground.Configuration;

public sealed class McpOptions
{
    public const int DefaultConnectTimeoutSeconds = 30;
    public const int DefaultToolTimeoutSeconds = 60;

    public string? ConfigPath { get; set; }
    public bool AllowStdio { get; set; } = true;
    public int ConnectTimeoutSeconds { get; set; } = DefaultConnectTimeoutSeconds;
    public int ToolTimeoutSeconds { get; set; } = DefaultToolTimeoutSeconds;
    public List<SeededMcpServerOptions> Servers { get; set; } = [];

    public string ResolveConfigPath()
    {
        if (!string.IsNullOrWhiteSpace(ConfigPath))
        {
            return Path.GetFullPath(ConfigPath.Trim());
        }

        if (OperatingSystem.IsWindows())
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(localAppData))
            {
                return Path.Combine(localAppData, "Surfacekraft", "playground-mcp.json");
            }
        }
        else
        {
            var xdgConfig = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if (!string.IsNullOrWhiteSpace(xdgConfig))
            {
                return Path.Combine(xdgConfig.Trim(), "surfacekraft", "playground-mcp.json");
            }

            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(home))
            {
                return Path.Combine(home, ".config", "surfacekraft", "playground-mcp.json");
            }
        }

        return Path.GetFullPath("playground-mcp.json");
    }
}
