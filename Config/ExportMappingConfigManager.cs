using System.IO;
using HAPSync.Utils;
using System.Text.Json;

namespace HAPSync.Config;

public static class ExportMappingConfigManager
{
    private const string ConfigFileName = "export-mapping-config.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static string GetConfigFilePath()
    {
        return Path.Combine(HAPSyncLogger.GetAppDataDirectory(), ConfigFileName);
        // Directory resolved via HAPSyncLogger.GetAppDataDirectory()
        // (AppData path returned above)
    }

    public static ExportMappingConfig Load()
    {
        var configPath = GetConfigFilePath();

        if (!File.Exists(configPath))
        {
            var defaultConfig = ExportMappingConfig.CreateDefault();
            Save(defaultConfig);
            return defaultConfig;
        }

        try
        {
            var json = File.ReadAllText(configPath);
            var config = JsonSerializer.Deserialize<ExportMappingConfig>(json, JsonOptions);
            return config ?? ExportMappingConfig.CreateDefault();
        }
        catch
        {
            HAPSyncLogger.LogWarning(nameof(ExportMappingConfigManager), $"Failed to load {configPath}, using defaults."); return ExportMappingConfig.CreateDefault();
        }
    }

    public static void Save(ExportMappingConfig config)
    {
        var configPath = GetConfigFilePath();
        try
        {
            var json = JsonSerializer.Serialize(config, JsonOptions);
            File.WriteAllText(configPath, json);
        }
        catch (Exception ex) { HAPSyncLogger.LogError(nameof(ExportMappingConfigManager), $"Failed to save {configPath}.", ex); }
    }
}

