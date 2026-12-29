using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Analysis;

namespace HAPSync.Validators;

/// <summary>
/// Validates building envelope elements (walls, roofs, floors, windows, doors)
/// for proper thermal properties and analytical surface generation for HAP export.
/// </summary>
public class BuildingEnvelopeValidator : IModelValidator
{
    public string Name => "Building Envelope Validator";

    public string Description =>
        "Validates walls, roofs, floors, windows, and doors have proper thermal properties for HAP.";

    public ValidationResult Validate(Document doc)
    {
        var result = ValidationResult.Create(Name);

        // Check wall constructions
        CheckWallConstructions(doc, result);

        // Check roof constructions
        CheckRoofConstructions(doc, result);

        // Check floor constructions
        CheckFloorConstructions(doc, result);

        // Check windows
        CheckWindows(doc, result);

        // Check room-bounding elements
        CheckRoomBoundingElements(doc, result);

        result.UpdateStatus();
        return result;
    }

    /// <summary>
    /// Checks walls for missing or invalid thermal properties.
    /// </summary>
    private static void CheckWallConstructions(Document doc, ValidationResult result)
    {
        var walls = new FilteredElementCollector(doc)
            .OfClass(typeof(Wall))
            .Cast<Wall>()
            .ToList();

        var wallTypes = walls
            .Select(w => w.WallType)
            .Where(t => t != null)
            .DistinctBy(t => t.Id)
            .ToList();

        foreach (var wallType in wallTypes)
        {
            // Check for thermal properties via compound structure
            var compoundStructure = wallType.GetCompoundStructure();
            
            if (compoundStructure == null)
            {
                // Curtain walls and other special types won't have compound structure
                if (wallType.Kind == WallKind.Basic)
                {
                    result.Issues.Add(new ValidationIssue
                    {
                        ElementId = wallType.Id,
                        Message = $"Wall type '{wallType.Name}' has no compound structure. " +
                                  "This may cause issues with HAP heat transfer calculations.",
                        Severity = IssueSeverity.Warning,
                        Category = "Wall Structure"
                    });
                }
                continue;
            }

            // Check if layers have materials with thermal properties
            bool hasThermalData = false;
            foreach (var layer in compoundStructure.GetLayers())
            {
                if (layer.MaterialId != ElementId.InvalidElementId)
                {
                    var material = doc.GetElement(layer.MaterialId) as Material;
                    if (material != null && material.ThermalAssetId != ElementId.InvalidElementId)
                    {
                        hasThermalData = true;
                        break;
                    }
                }
            }

            if (!hasThermalData)
            {
                result.Issues.Add(new ValidationIssue
                {
                    ElementId = wallType.Id,
                    Message = $"Wall type '{wallType.Name}' has no layers with thermal properties. " +
                              "Assign materials with thermal assets for accurate R-value calculations.",
                    Severity = IssueSeverity.Warning,
                    Category = "Wall Thermal Properties"
                });
            }
        }

        // Check for exterior walls specifically
        var exteriorWalls = walls
            .Where(w => IsExteriorWall(w))
            .ToList();

        if (exteriorWalls.Count == 0 && walls.Count > 0)
        {
            result.Issues.Add(new ValidationIssue
            {
                Message = "No exterior walls detected. Verify wall Function parameters are set correctly.",
                Severity = IssueSeverity.Warning,
                Category = "Wall Classification"
            });
        }
    }

    /// <summary>
    /// Checks roof constructions for thermal properties.
    /// </summary>
    private static void CheckRoofConstructions(Document doc, ValidationResult result)
    {
        var roofs = new FilteredElementCollector(doc)
            .OfClass(typeof(RoofBase))
            .Cast<RoofBase>()
            .ToList();

        if (roofs.Count == 0)
        {
            result.Issues.Add(new ValidationIssue
            {
                Message = "No roof elements found. HAP requires roof definition for accurate load calculations.",
                Severity = IssueSeverity.Warning,
                Category = "Roof Elements"
            });
            return;
        }

        var roofTypes = roofs
            .Select(r => doc.GetElement(r.GetTypeId()) as RoofType)
            .Where(t => t != null)
            .DistinctBy(t => t!.Id)
            .ToList();

        foreach (var roofType in roofTypes)
        {
            if (roofType == null) continue;

            var compoundStructure = roofType.GetCompoundStructure();
            
            if (compoundStructure == null)
            {
                result.Issues.Add(new ValidationIssue
                {
                    ElementId = roofType.Id,
                    Message = $"Roof type '{roofType.Name}' has no compound structure defined.",
                    Severity = IssueSeverity.Warning,
                    Category = "Roof Structure"
                });
            }
        }
    }

    /// <summary>
    /// Checks floor constructions for thermal properties.
    /// </summary>
    private static void CheckFloorConstructions(Document doc, ValidationResult result)
    {
        var floors = new FilteredElementCollector(doc)
            .OfClass(typeof(Floor))
            .Cast<Floor>()
            .ToList();

        // Focus on floors that are likely on grade or over unconditioned space
        var floorTypes = floors
            .Select(f => f.FloorType)
            .Where(t => t != null)
            .DistinctBy(t => t.Id)
            .ToList();

        foreach (var floorType in floorTypes)
        {
            var compoundStructure = floorType.GetCompoundStructure();

            if (compoundStructure == null)
            {
                result.Issues.Add(new ValidationIssue
                {
                    ElementId = floorType.Id,
                    Message = $"Floor type '{floorType.Name}' has no compound structure. " +
                              "This may affect slab-on-grade or exposed floor calculations in HAP.",
                    Severity = IssueSeverity.Info,
                    Category = "Floor Structure"
                });
            }
        }
    }

    /// <summary>
    /// Checks windows for thermal and solar properties.
    /// </summary>
    private static void CheckWindows(Document doc, ValidationResult result)
    {
        var windows = new FilteredElementCollector(doc)
            .OfCategory(BuiltInCategory.OST_Windows)
            .WhereElementIsNotElementType()
            .Cast<FamilyInstance>()
            .ToList();

        if (windows.Count == 0)
        {
            result.Issues.Add(new ValidationIssue
            {
                Message = "No windows found in the model. " +
                          "If this is intentional, ignore this message.",
                Severity = IssueSeverity.Info,
                Category = "Windows"
            });
            return;
        }

        // Check window types for analytical glazing properties (U-value, SHGC, VLT)
        var windowTypes = windows
            .Select(w => w.Symbol)
            .Where(t => t != null)
            .DistinctBy(t => t.Id)
            .ToList();

        int missingGlazingData = 0;
        foreach (var wt in windowTypes)
        {
            var uVal = wt.LookupParameter("Heat Transfer Coefficient (U)");
            var shgc = wt.LookupParameter("Solar Heat Gain Coefficient");
            bool hasU = uVal != null && uVal.HasValue && uVal.AsDouble() > 0;
            bool hasShgc = shgc != null && shgc.HasValue && shgc.AsDouble() > 0;

            if (!hasU || !hasShgc)
            {
                missingGlazingData++;
                result.Issues.Add(new ValidationIssue
                {
                    ElementId = wt.Id,
                    Message = $"Window type '{wt.Name}' is missing analytical glazing properties " +
                              $"({(!hasU ? "U-value" : "")}{(!hasU && !hasShgc ? " & " : "")}{(!hasShgc ? "SHGC" : "")}). " +
                              "Assign Analytical Construction on the window type for accurate HAP solar/conduction loads.",
                    Severity = IssueSeverity.Warning,
                    Category = "Glazing Thermal Properties"
                });
            }
        }

        result.Issues.Add(new ValidationIssue
        {
            Message = $"Found {windows.Count} windows across {windowTypes.Count} types ({missingGlazingData} type(s) missing U-value/SHGC).",
            Severity = IssueSeverity.Info,
            Category = "Window Count"
        });
    }

    /// <summary>
    /// Checks that room-bounding elements are properly configured.
    /// </summary>
    private static void CheckRoomBoundingElements(Document doc, ValidationResult result)
    {
        // Check for room/space bounding walls
        var roomBoundingWalls = new FilteredElementCollector(doc)
            .OfClass(typeof(Wall))
            .Cast<Wall>()
            .Where(w => w.get_Parameter(BuiltInParameter.WALL_ATTR_ROOM_BOUNDING)?.AsInteger() == 1)
            .ToList();

        if (roomBoundingWalls.Count == 0)
        {
            result.Issues.Add(new ValidationIssue
            {
                Message = "No room-bounding walls found. " +
                          "Ensure walls are set as Room Bounding for proper space boundaries.",
                Severity = IssueSeverity.Error,
                Category = "Room Boundaries"
            });
        }
        else
        {
            // Check what percentage of walls are room-bounding
            var allWalls = new FilteredElementCollector(doc)
                .OfClass(typeof(Wall))
                .GetElementCount();

            double percentage = (double)roomBoundingWalls.Count / allWalls * 100;
            
            if (percentage < 50)
            {
                result.Issues.Add(new ValidationIssue
                {
                    Message = $"Only {percentage:F0}% of walls are room-bounding. " +
                              "Verify all enclosing walls are set as Room Bounding.",
                    Severity = IssueSeverity.Warning,
                    Category = "Room Boundaries"
                });
            }
        }
    }

    private static bool IsExteriorWall(Wall wall)
    {
        var functionParam = wall.get_Parameter(BuiltInParameter.FUNCTION_PARAM);
        if (functionParam != null && functionParam.HasValue)
        {
            var function = (WallFunction)functionParam.AsInteger();
            return function == WallFunction.Exterior;
        }
        return false;
    }
}
