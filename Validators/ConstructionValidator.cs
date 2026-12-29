using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;

namespace HAPSync.Validators;

/// <summary>
/// Validates that all elements have proper construction assignments
/// with materials that have thermal properties defined.
/// This ensures HAP can calculate accurate heat transfer values.
/// </summary>
public class ConstructionValidator : IModelValidator
{
    public string Name => "Construction Assignment Validator";

    public string Description =>
        "Validates that all envelope elements have construction types with thermal properties.";

    public ValidationResult Validate(Document doc)
    {
        var result = ValidationResult.Create(Name);

        // Check material thermal properties
        CheckMaterialThermalProperties(doc, result);

        // Check space conditioning types
        CheckSpaceConditioningTypes(doc, result);

        // Check for analytical model
        CheckAnalyticalModel(doc, result);

        result.UpdateStatus();
        return result;
    }

    /// <summary>
    /// Checks that materials used in constructions have thermal properties defined.
    /// </summary>
    private static void CheckMaterialThermalProperties(Document doc, ValidationResult result)
    {
        // Only check materials actually referenced by building envelope types (walls, roofs, floors)
        var usedMaterialIds = new HashSet<ElementId>();

        foreach (var wallType in new FilteredElementCollector(doc).OfClass(typeof(WallType)).Cast<WallType>())
            CollectCompoundMaterials(wallType.GetCompoundStructure(), usedMaterialIds);
        foreach (var roofType in new FilteredElementCollector(doc).OfClass(typeof(RoofType)).Cast<RoofType>())
            CollectCompoundMaterials(roofType.GetCompoundStructure(), usedMaterialIds);
        foreach (var floorType in new FilteredElementCollector(doc).OfClass(typeof(FloorType)).Cast<FloorType>())
            CollectCompoundMaterials(floorType.GetCompoundStructure(), usedMaterialIds);

        var materials = usedMaterialIds
            .Select(id => doc.GetElement(id) as Material)
            .Where(m => m != null)
            .Cast<Material>()
            .ToList();

        int missingThermalCount = 0;
        
        foreach (var material in materials)
        {
            // Check if material has thermal asset
            var thermalAssetId = material.ThermalAssetId;
            
            if (thermalAssetId == ElementId.InvalidElementId)
            {
                missingThermalCount++;
                
                // Only report first 10 to avoid flooding
                if (missingThermalCount <= 10)
                {
                    result.Issues.Add(new ValidationIssue
                    {
                        ElementId = material.Id,
                        Message = $"Material '{material.Name}' has no thermal properties. " +
                                  "Assign a Physical asset with thermal conductivity.",
                        Severity = IssueSeverity.Info,
                        Category = "Material Thermal Properties"
                    });
                }
            }
            else
            {
                // Verify thermal asset has conductivity
                var thermalAsset = doc.GetElement(thermalAssetId) as PropertySetElement;
                if (thermalAsset != null)
                {
                    try
                    {
                        var schema = thermalAsset.GetThermalAsset();
                        if (schema != null)
                        {
                            double conductivity = schema.ThermalConductivity;
                            if (conductivity <= 0)
                            {
                                result.Issues.Add(new ValidationIssue
                                {
                                    ElementId = material.Id,
                                    Message = $"Material '{material.Name}' has zero thermal conductivity. " +
                                              "This will cause issues with U-value calculations.",
                                    Severity = IssueSeverity.Warning,
                                    Category = "Material Thermal Properties"
                                });
                            }
                        }
                    }
                    catch
                    {
                        // Could not read thermal asset
                    }
                }
            }
        }

        if (missingThermalCount > 10)
        {
            result.Issues.Add(new ValidationIssue
            {
                Message = $"... and {missingThermalCount - 10} more materials without thermal properties.",
                Severity = IssueSeverity.Info,
                Category = "Material Thermal Properties"
            });
        }
    }

    /// <summary>
    /// Checks space conditioning type assignments.
    /// </summary>
    private static void CheckSpaceConditioningTypes(Document doc, ValidationResult result)
    {
        var spaces = new FilteredElementCollector(doc)
            .OfClass(typeof(SpatialElement))
            .OfCategory(BuiltInCategory.OST_MEPSpaces)
            .Cast<Space>()
            .Where(s => s.Area > 0)
            .ToList();

        foreach (var space in spaces)
        {
            // Check conditioning type using LookupParameter
            var conditionTypeParam = space.LookupParameter("Condition Type");
            string conditionType = conditionTypeParam?.AsValueString()?.ToLowerInvariant() ?? "";
            
            bool isUnconditioned = conditionType.Contains("unconditioned") || 
                                   string.IsNullOrEmpty(conditionType);
            
            if (isUnconditioned)
            {
                // Check if space name suggests it should be conditioned
                string spaceName = (space.Name ?? "").ToLowerInvariant();
                bool likelyConditioned = spaceName.Contains("office") ||
                                        spaceName.Contains("conference") ||
                                        spaceName.Contains("lobby") ||
                                        spaceName.Contains("classroom");
                
                if (likelyConditioned)
                {
                    result.Issues.Add(new ValidationIssue
                    {
                        ElementId = space.Id,
                        Message = $"Space '{GetSpaceName(space)}' appears unconditioned " +
                                  "but its name suggests it should be conditioned.",
                        Severity = IssueSeverity.Info,
                        Category = "Space Conditioning"
                    });
                }
            }

            // Check space type assignment via name
            string name = space.Name ?? "";
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("Space"))
            {
                result.Issues.Add(new ValidationIssue
                {
                    ElementId = space.Id,
                    Message = $"Space '{GetSpaceName(space)}' has a generic name. " +
                              "Consider using descriptive names for better HAP mapping.",
                    Severity = IssueSeverity.Info,
                    Category = "Space Naming"
                });
            }
        }
    }

    /// <summary>
    /// Checks for energy analysis model availability.
    /// </summary>
    private static void CheckAnalyticalModel(Document doc, ValidationResult result)
    {
        // Check if energy settings are configured
        try
        {
            var energyDataSettings = Autodesk.Revit.DB.Analysis.EnergyDataSettings.GetFromDocument(doc);
            
            if (energyDataSettings == null)
            {
                result.Issues.Add(new ValidationIssue
                {
                    Message = "Energy Analysis settings not found. " +
                              "Configure Energy Settings before gbXML export.",
                    Severity = IssueSeverity.Warning,
                    Category = "Energy Settings"
                });
                return;
            }

            // Check building type
            var buildingType = energyDataSettings.BuildingType;
            if (buildingType == Autodesk.Revit.DB.Analysis.gbXMLBuildingType.NoOfBuildingTypes)
            {
                result.Issues.Add(new ValidationIssue
                {
                    Message = "Building Type not set in Energy Settings. " +
                              "Set an appropriate building type for HAP.",
                    Severity = IssueSeverity.Warning,
                    Category = "Energy Settings"
                });
            }
        }
        catch
        {
            result.Issues.Add(new ValidationIssue
            {
                Message = "Could not access Energy Analysis settings. " +
                          "Verify Energy Settings are configured.",
                Severity = IssueSeverity.Warning,
                Category = "Energy Settings"
            });
        }
    }

    private static void CollectCompoundMaterials(CompoundStructure? cs, HashSet<ElementId> target)
    {
        if (cs == null) return;
        foreach (var layer in cs.GetLayers())
        {
            if (layer.MaterialId != ElementId.InvalidElementId)
                target.Add(layer.MaterialId);
        }
    }

    private static string GetSpaceName(Space space)
    {
        string name = space.Name ?? "";
        string number = space.Number ?? "";

        if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(number))
            return $"{number} - {name}";
        if (!string.IsNullOrEmpty(number))
            return number;
        if (!string.IsNullOrEmpty(name))
            return name;

        return $"ID:{space.Id.Value}";
    }
}
