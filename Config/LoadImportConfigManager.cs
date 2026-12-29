using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Autodesk.Revit.DB;
using HAPSync.Utils;

namespace HAPSync.Config;

public static class LoadImportConfigManager
{
    private const string ConfigFileName = "load-import-config.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string GetConfigFilePath(Document? doc = null)
    {
        if (doc != null && !doc.IsWorkshared && !string.IsNullOrEmpty(doc.PathName))
        {
            var dir = Path.GetDirectoryName(doc.PathName);
            if (!string.IsNullOrEmpty(dir))
            {
                var docName = Path.GetFileNameWithoutExtension(doc.PathName);
                var projectConfig = Path.Combine(dir, $"{docName}_{ConfigFileName}");
                if (File.Exists(projectConfig))
                    return projectConfig;
            }
        }

        return Path.Combine(HAPSyncLogger.GetAppDataDirectory(), ConfigFileName);
    }

    public static LoadImportConfig Load(Document? doc = null)
    {
        var configPath = GetConfigFilePath(doc);

        if (!File.Exists(configPath))
        {
            var defaultConfig = LoadImportConfig.CreateDefault();
            Save(doc, defaultConfig);
            return defaultConfig;
        }

        try
        {
            var json = File.ReadAllText(configPath);
            var config = JsonSerializer.Deserialize<LoadImportConfig>(json, JsonOptions);
            return config ?? LoadImportConfig.CreateDefault();
        }
        catch (Exception ex)
        {
            HAPSyncLogger.LogError(nameof(LoadImportConfigManager), $"Failed to load {configPath}, using defaults.", ex);
            return LoadImportConfig.CreateDefault();
        }
    }

    public static void Save(Document? doc, LoadImportConfig config)
    {
        var configPath = GetConfigFilePath(doc);
        try
        {
            var json = JsonSerializer.Serialize(config, JsonOptions);
            File.WriteAllText(configPath, json);
        }
        catch (Exception ex)
        {
            HAPSyncLogger.LogError(nameof(LoadImportConfigManager), $"Failed to save {configPath}.", ex);
        }
    }
}
