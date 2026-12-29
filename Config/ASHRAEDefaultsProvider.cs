using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using HAPSync.Models;
using HAPSync.Utils;

namespace HAPSync.Config;

public static class ASHRAEDefaultsProvider
{
    private const string ConfigFileName = "ashrae-defaults.json";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string GetConfigFilePath() => Path.Combine(HAPSyncLogger.GetAppDataDirectory(), ConfigFileName);

    public static ASHRAEDefaultsConfig LoadConfig()
    {
        var path = GetConfigFilePath();
        if (!File.Exists(path))
        {
            var def = ASHRAEDefaultsConfig.CreateDefault();
            SaveConfig(def);
            return def;
        }
        try
        {
            var cfg = JsonSerializer.Deserialize<ASHRAEDefaultsConfig>(File.ReadAllText(path), JsonOptions);
            if (cfg != null && cfg.SpaceTypes.Count > 0)
            {
                cfg.SpaceTypes = new Dictionary<string, ASHRAEDefaults>(cfg.SpaceTypes, StringComparer.OrdinalIgnoreCase);
                return cfg;
            }
        }
        catch (Exception ex)
        {
            HAPSyncLogger.LogError(nameof(ASHRAEDefaultsProvider), $"Failed to load {path}, using defaults.", ex);
        }
        return ASHRAEDefaultsConfig.CreateDefault();
    }

    public static void SaveConfig(ASHRAEDefaultsConfig config)
    {
        var path = GetConfigFilePath();
        try { File.WriteAllText(path, JsonSerializer.Serialize(config, JsonOptions)); }
        catch (Exception ex) { HAPSyncLogger.LogError(nameof(ASHRAEDefaultsProvider), $"Failed to save {path}.", ex); }
    }

    public static ASHRAEDefaults? GetDefaults(string spaceType, ASHRAEDefaultsConfig? config = null)
    {
        if (string.IsNullOrWhiteSpace(spaceType)) return null;
        var table = (config ?? LoadConfig()).SpaceTypes;

        // 1. Exact match first
        if (table.TryGetValue(spaceType.Trim(), out var exact))
            return exact;

        // 2. Longest substring match (e.g., "Open Office" beats "Office", "Office Corridor" beats "Office")
        var bestKey = table.Keys
            .Where(k => !string.IsNullOrEmpty(k) && spaceType.Contains(k, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(k => k.Length)
            .FirstOrDefault();

        return bestKey != null ? table[bestKey] : null;
    }
}
