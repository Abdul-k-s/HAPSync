using System.IO;
using System.Reflection;
using System.Text.Json;

namespace HAPSync.Config;

/// <summary>
/// Manages loading and saving of space validation configuration.
/// </summary>
public static class SpaceValidationConfigManager
{
    private const string ConfigFileName = "space-validation-config.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>
    /// Gets the path to the configuration file.
    /// </summary>
    private static string GetConfigFilePath()
    {
        var assemblyLocation = Assembly.GetExecutingAssembly().Location;
        var directory = Path.GetDirectoryName(assemblyLocation) ?? "";
        return Path.Combine(directory, ConfigFileName);
    }

    /// <summary>
    /// Loads the configuration from file, or creates default if not exists.
    /// </summary>
    public static SpaceValidationConfig Load()
    {
        var configPath = GetConfigFilePath();

        if (!File.Exists(configPath))
        {
            var defaultConfig = SpaceValidationConfig.CreateDefault();
            Save(defaultConfig);
            return defaultConfig;
        }

        try
        {
            var json = File.ReadAllText(configPath);
            var config = JsonSerializer.Deserialize<SpaceValidationConfig>(json, JsonOptions);
            return config ?? SpaceValidationConfig.CreateDefault();
        }
        catch
        {
            return SpaceValidationConfig.CreateDefault();
        }
    }

    /// <summary>
    /// Saves the configuration to file.
    /// </summary>
    public static void Save(SpaceValidationConfig config)
    {
        var configPath = GetConfigFilePath();

        try
        {
            var json = JsonSerializer.Serialize(config, JsonOptions);
            File.WriteAllText(configPath, json);
        }
        catch
        {
            // Silently fail if we can't write config
        }
    }

    /// <summary>
    /// Resets configuration to defaults.
    /// </summary>
    public static SpaceValidationConfig Reset()
    {
        var defaultConfig = SpaceValidationConfig.CreateDefault();
        Save(defaultConfig);
        return defaultConfig;
    }
}
