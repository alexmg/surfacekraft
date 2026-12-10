namespace Surfacekraft.A2ui.Playground.Configuration;

public sealed class ModelProvidersOptions
{
    public string? ConfigPath { get; set; }
    public string? DefaultProviderId { get; set; }
    public List<SeededModelProviderOptions> Profiles { get; set; } = [];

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
                return Path.Combine(localAppData, "Surfacekraft", "playground-providers.json");
            }
        }
        else
        {
            var xdgConfig = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if (!string.IsNullOrWhiteSpace(xdgConfig))
            {
                return Path.Combine(xdgConfig.Trim(), "surfacekraft", "playground-providers.json");
            }

            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(home))
            {
                return Path.Combine(home, ".config", "surfacekraft", "playground-providers.json");
            }
        }

        return Path.GetFullPath("playground-providers.json");
    }
}
