using System.IO;
using System.Text.Json;
using HAPSync.Utils;

namespace HAPSync.Config;

/// <summary>
/// Manages loading and saving of space validation configuration under %APPDATA%\HAPSync.
/// </summary>
public static class SpaceValidationConfigManager
{
    private const string ConfigFileName = "space-validation-config.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static string GetConfigFilePath()
    {
        return Path.Combine(HAPSyncLogger.GetAppDataDirectory(), ConfigFileName);
    }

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
        catch (Exception ex)
        {
            HAPSyncLogger.LogError(nameof(SpaceValidationConfigManager), $"Failed to load {configPath}, using defaults.", ex);
            return SpaceValidationConfig.CreateDefault();
        }
    }

    public static void Save(SpaceValidationConfig config)
    {
        var configPath = GetConfigFilePath();

        try
        {
            var json = JsonSerializer.Serialize(config, JsonOptions);
            File.WriteAllText(configPath, json);
        }
        catch (Exception ex)
        {
            HAPSyncLogger.LogError(nameof(SpaceValidationConfigManager), $"Failed to save {configPath}.", ex);
        }
    }

    public static SpaceValidationConfig Reset()
    {
        var defaultConfig = SpaceValidationConfig.CreateDefault();
        Save(defaultConfig);
        return defaultConfig;
    }
}
