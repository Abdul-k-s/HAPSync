using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Analysis;
using HAPSync.Models;
using HAPSync.Config;
using HAPSync.Utils;

namespace HAPSync.Export;

public class GbXmlExporter
{
    private readonly Document _doc;
    private readonly GbXmlExportOptions _options;
    private readonly ExportMappingConfig _mappingConfig;

    public GbXmlExporter(Document doc, GbXmlExportOptions? options = null)
    {
        _doc = doc;
        _options = options ?? new GbXmlExportOptions();
        _mappingConfig = ExportMappingConfigManager.Load();
    }

    public ExportResult Export(string outputPath, Func<List<ProposedAction>, bool>? reviewCallback = null)
    {
        var result = new ExportResult { OutputPath = outputPath };
        string? tempPath = null;

        try
        {
            var energyOptions = GetEnergyAnalysisOptions();
            tempPath = Path.Combine(Path.GetTempPath(), $"HAPSync_temp_{Guid.NewGuid():N}.xml");

            bool exported = ExportToGbXml(tempPath, energyOptions);
            if (!exported)
            {
                result.Success = false;
                result.Errors.Add("Revit gbXML export failed. Check energy model settings.");
                return result;
            }

            var doc = XDocument.Load(tempPath);
            
            var postProcessor = new GbXmlPostProcessor(_mappingConfig, _options.MapSpaceTypes, _options.RemoveMicroSlivers);
            var actions = postProcessor.Process(doc, result.Warnings);

            if (actions.Any())
            {
                bool proceed = reviewCallback?.Invoke(actions) ?? true;
                if (!proceed)
                {
                    result.Success = false;
                    result.Errors.Add("Export cancelled during action review.");
                    return result;
                }

                foreach (var action in actions.Where(a => a.IsApproved && a.HasExecutableAction))
                {
                    if (action.Execute())
                    {
                        result.FixesApplied++;
                    }
                }
            }

            doc.Save(outputPath);
            
            result.Success = true;
            result.ProposedActions = actions;
        }
        catch (Exception ex)
        {
            HAPSyncLogger.LogError(nameof(GbXmlExporter), $"Export failed for '{outputPath}'.", ex);
            result.Success = false;
            result.Errors.Add($"Export failed: {ex.Message}");
        }
        finally
        {
            try
            {
                if (!string.IsNullOrEmpty(tempPath) && File.Exists(tempPath))
                    File.Delete(tempPath);
            }
            catch (Exception ex)
            {
                HAPSyncLogger.LogWarning(nameof(GbXmlExporter), $"Could not delete temporary file '{tempPath}': {ex.Message}");
            }
        }

        return result;
    }

    private EnergyAnalysisDetailModelOptions GetEnergyAnalysisOptions()
    {
        return new EnergyAnalysisDetailModelOptions
        {
            Tier = _options.IncludeSecondLevelBoundaries ? EnergyAnalysisDetailModelTier.SecondLevelBoundaries : EnergyAnalysisDetailModelTier.FirstLevelBoundaries,
            EnergyModelType = EnergyModelType.SpatialElement
        };
    }

    private bool ExportToGbXml(string path, EnergyAnalysisDetailModelOptions energyOptions)
    {
        bool result = false;
        using (var tg = new TransactionGroup(_doc, "Temp Energy Model Export"))
        {
            tg.Start();
            using (var t = new Transaction(_doc, "Create Energy Model"))
            {
                t.Start();
                var energyModel = EnergyAnalysisDetailModel.Create(_doc, energyOptions);
                t.Commit();
                
                if (energyModel != null)
                {
                    var gbXmlOptions = new GBXMLExportOptions
                    {
                        ExportEnergyModelType = ExportEnergyModelType.SpatialElement
                    };
                    result = _doc.Export(Path.GetDirectoryName(path)!, Path.GetFileName(path), gbXmlOptions);
                }
            }
            tg.RollBack();
        }
        return result;
    }
}

public class GbXmlExportOptions
{
    public bool IncludeSecondLevelBoundaries { get; set; } = true;
    public bool RemoveMicroSlivers { get; set; } = true;
    public bool MapSpaceTypes { get; set; } = true;
}

public class ExportResult
{
    public bool Success { get; set; }
    public string OutputPath { get; set; } = "";
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public int FixesApplied { get; set; }
    public List<ProposedAction> ProposedActions { get; set; } = new();
}

