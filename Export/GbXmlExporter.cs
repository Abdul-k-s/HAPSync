using System.IO;
using System.Xml.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Analysis;

namespace HAPSync.Export;

/// <summary>
/// Enhanced gbXML exporter with HAP-specific optimizations.
/// </summary>
public class GbXmlExporter
{
    private readonly Document _doc;
    private readonly GbXmlExportOptions _options;

    public GbXmlExporter(Document doc, GbXmlExportOptions? options = null)
    {
        _doc = doc;
        _options = options ?? new GbXmlExportOptions();
    }

    /// <summary>
    /// Exports the model to gbXML with HAP optimizations.
    /// </summary>
    public ExportResult Export(string outputPath)
    {
        var result = new ExportResult { OutputPath = outputPath };

        try
        {
            // Configure energy analysis options
            var energyOptions = GetEnergyAnalysisOptions();

            // Export using Revit's built-in gbXML export
            string tempPath = Path.Combine(
                Path.GetTempPath(),
                $"HAPSync_temp_{Guid.NewGuid():N}.xml");

            bool exported = ExportToGbXml(tempPath, energyOptions);

            if (!exported)
            {
                result.Success = false;
                result.Errors.Add("Revit gbXML export failed. Check energy model settings.");
                return result;
            }

            // Post-process the gbXML for HAP compatibility
            var processedXml = PostProcessGbXml(tempPath, result);

            // Save to final location
            processedXml.Save(outputPath);

            // Clean up temp file
            if (File.Exists(tempPath))
                File.Delete(tempPath);

            result.Success = true;
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Errors.Add($"Export failed: {ex.Message}");
        }

        return result;
    }

    private EnergyAnalysisDetailModelOptions GetEnergyAnalysisOptions()
    {
        var options = new EnergyAnalysisDetailModelOptions
        {
            Tier = EnergyAnalysisDetailModelTier.SecondLevelBoundaries,
            EnergyModelType = EnergyModelType.SpatialElement
        };

        return options;
    }

    private bool ExportToGbXml(string path, EnergyAnalysisDetailModelOptions energyOptions)
    {
        // Create energy analysis detail model
        var energyModel = EnergyAnalysisDetailModel.Create(_doc, energyOptions);

        if (energyModel == null)
            return false;

        // Get the gbXML export options
        var gbXmlOptions = new GBXMLExportOptions
        {
            ExportEnergyModelType = ExportEnergyModelType.SpatialElement
        };

        // Export
        return _doc.Export(Path.GetDirectoryName(path)!, Path.GetFileName(path), gbXmlOptions);
    }

    /// <summary>
    /// Post-processes the gbXML to fix common issues and optimize for HAP.
    /// </summary>
    private XDocument PostProcessGbXml(string inputPath, ExportResult result)
    {
        var doc = XDocument.Load(inputPath);
        XNamespace ns = "http://www.gbxml.org/schema";

        int fixCount = 0;

        // Fix 1: Ensure all spaces have valid IDs
        fixCount += FixSpaceIds(doc, ns, result);

        // Fix 2: Ensure surfaces have proper adjacency references
        fixCount += FixSurfaceAdjacencies(doc, ns, result);

        // Fix 3: Clean up invalid CAD object IDs
        fixCount += CleanCadObjectIds(doc, ns, result);

        // Fix 4: Ensure proper space type mappings for HAP
        fixCount += MapSpaceTypesForHap(doc, ns, result);

        // Fix 5: Validate and fix construction references
        fixCount += FixConstructionReferences(doc, ns, result);

        // Fix 6: Ensure zones are properly defined
        fixCount += EnsureZoneDefinitions(doc, ns, result);

        result.FixesApplied = fixCount;

        return doc;
    }

    private int FixSpaceIds(XDocument doc, XNamespace ns, ExportResult result)
    {
        int fixes = 0;
        var spaces = doc.Descendants(ns + "Space").ToList();

        foreach (var space in spaces)
        {
            var idAttr = space.Attribute("id");
            if (idAttr == null || string.IsNullOrWhiteSpace(idAttr.Value))
            {
                // Generate a unique ID
                string newId = $"sp-{Guid.NewGuid():N}".Substring(0, 20);
                space.SetAttributeValue("id", newId);
                fixes++;
                result.Warnings.Add($"Generated missing space ID: {newId}");
            }
        }

        return fixes;
    }

    private int FixSurfaceAdjacencies(XDocument doc, XNamespace ns, ExportResult result)
    {
        int fixes = 0;
        var surfaces = doc.Descendants(ns + "Surface").ToList();
        var spaceIds = doc.Descendants(ns + "Space")
            .Select(s => s.Attribute("id")?.Value)
            .Where(id => !string.IsNullOrEmpty(id))
            .ToHashSet();

        foreach (var surface in surfaces)
        {
            var adjacencies = surface.Elements(ns + "AdjacentSpaceId").ToList();

            foreach (var adj in adjacencies)
            {
                var spaceIdRef = adj.Attribute("spaceIdRef")?.Value;
                if (!string.IsNullOrEmpty(spaceIdRef) && !spaceIds.Contains(spaceIdRef))
                {
                    // Invalid space reference - remove it
                    adj.Remove();
                    fixes++;
                    result.Warnings.Add($"Removed invalid space reference: {spaceIdRef}");
                }
            }
        }

        return fixes;
    }

    private int CleanCadObjectIds(XDocument doc, XNamespace ns, ExportResult result)
    {
        int fixes = 0;

        // Remove CADObjectId elements that contain invalid characters
        var cadObjects = doc.Descendants(ns + "CADObjectId").ToList();

        foreach (var cad in cadObjects)
        {
            string value = cad.Value ?? "";
            
            // HAP may have issues with certain special characters
            if (value.Contains('\0') || value.Contains('\x1f'))
            {
                cad.Value = value.Replace("\0", "").Replace("\x1f", "_");
                fixes++;
            }
        }

        return fixes;
    }

    private int MapSpaceTypesForHap(XDocument doc, XNamespace ns, ExportResult result)
    {
        int fixes = 0;
        var spaces = doc.Descendants(ns + "Space").ToList();

        // HAP recognizes specific space type values
        var hapSpaceTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "office", "OfficeEnclosed" },
            { "open office", "OfficeOpenPlan" },
            { "conference", "ConferenceRoom" },
            { "meeting", "ConferenceRoom" },
            { "corridor", "Corridor" },
            { "hallway", "Corridor" },
            { "lobby", "Lobby" },
            { "restroom", "Restroom" },
            { "bathroom", "Restroom" },
            { "storage", "Storage" },
            { "mechanical", "Mechanical" },
            { "electrical", "ElectricalMechanical" },
            { "data center", "DataCenter" },
            { "server", "DataCenter" },
            { "kitchen", "Kitchen" },
            { "break room", "BreakRoom" },
            { "cafeteria", "DiningArea" },
            { "classroom", "Classroom" },
            { "laboratory", "Laboratory" },
            { "retail", "Retail" },
            { "warehouse", "Warehouse" }
        };

        foreach (var space in spaces)
        {
            var spaceType = space.Attribute("spaceType")?.Value;
            var spaceName = space.Element(ns + "Name")?.Value ?? "";

            if (string.IsNullOrEmpty(spaceType) || spaceType == "NoSpaceType")
            {
                // Try to infer from name
                foreach (var mapping in hapSpaceTypes)
                {
                    if (spaceName.Contains(mapping.Key, StringComparison.OrdinalIgnoreCase))
                    {
                        space.SetAttributeValue("spaceType", mapping.Value);
                        fixes++;
                        break;
                    }
                }
            }
        }

        return fixes;
    }

    private int FixConstructionReferences(XDocument doc, XNamespace ns, ExportResult result)
    {
        int fixes = 0;
        var constructions = doc.Descendants(ns + "Construction")
            .Select(c => c.Attribute("id")?.Value)
            .Where(id => !string.IsNullOrEmpty(id))
            .ToHashSet();

        var surfaces = doc.Descendants(ns + "Surface").ToList();

        foreach (var surface in surfaces)
        {
            var constructionRef = surface.Attribute("constructionIdRef")?.Value;

            if (!string.IsNullOrEmpty(constructionRef) && !constructions.Contains(constructionRef))
            {
                // Invalid construction reference - use a default based on surface type
                var surfaceType = surface.Attribute("surfaceType")?.Value ?? "";
                string defaultConstruction = GetDefaultConstructionId(doc, ns, surfaceType);

                if (!string.IsNullOrEmpty(defaultConstruction))
                {
                    surface.SetAttributeValue("constructionIdRef", defaultConstruction);
                    fixes++;
                    result.Warnings.Add($"Fixed invalid construction reference on surface");
                }
            }
        }

        return fixes;
    }

    private string GetDefaultConstructionId(XDocument doc, XNamespace ns, string surfaceType)
    {
        var constructions = doc.Descendants(ns + "Construction").ToList();

        // Try to find a matching construction by name
        string searchTerm = surfaceType.ToLower() switch
        {
            "exteriorwall" => "wall",
            "roof" => "roof",
            "interiorwall" => "wall",
            "interiorfloor" => "floor",
            "exteriorfloor" => "floor",
            "slabongrade" => "slab",
            _ => ""
        };

        if (string.IsNullOrEmpty(searchTerm))
            return "";

        var match = constructions.FirstOrDefault(c =>
            c.Attribute("id")?.Value?.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) == true);

        return match?.Attribute("id")?.Value ?? "";
    }

    private int EnsureZoneDefinitions(XDocument doc, XNamespace ns, ExportResult result)
    {
        int fixes = 0;
        var zones = doc.Descendants(ns + "Zone").ToList();
        var spaces = doc.Descendants(ns + "Space").ToList();

        // Ensure all spaces reference a valid zone
        var zoneIds = zones
            .Select(z => z.Attribute("id")?.Value)
            .Where(id => !string.IsNullOrEmpty(id))
            .ToHashSet();

        foreach (var space in spaces)
        {
            var zoneRef = space.Attribute("zoneIdRef")?.Value;

            // If no zone reference, check if we should create one
            if (string.IsNullOrEmpty(zoneRef))
            {
                // HAP can work without explicit zone assignments
                // but it's better to have them
                result.Warnings.Add($"Space '{space.Attribute("id")?.Value}' has no zone assignment");
            }
            else if (!zoneIds.Contains(zoneRef))
            {
                // Invalid zone reference
                space.SetAttributeValue("zoneIdRef", null);
                fixes++;
                result.Warnings.Add($"Removed invalid zone reference from space");
            }
        }

        return fixes;
    }
}

/// <summary>
/// Options for gbXML export.
/// </summary>
public class GbXmlExportOptions
{
    public bool IncludeSecondLevelBoundaries { get; set; } = true;
    public bool ExportInternalLoads { get; set; } = true;
    public bool SimplifyGeometry { get; set; } = false;
    public bool MapSpaceTypes { get; set; } = true;
}

/// <summary>
/// Result of a gbXML export operation.
/// </summary>
public class ExportResult
{
    public bool Success { get; set; }
    public string OutputPath { get; set; } = "";
    public List<string> Errors { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
    public int FixesApplied { get; set; }
}
