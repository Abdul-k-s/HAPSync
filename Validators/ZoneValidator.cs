using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;

namespace HAPSync.Validators;

/// <summary>
/// Validates HVAC zones in the Revit model for HAP export compatibility.
/// Checks for unzoned spaces, empty zones, and zone assignments.
/// </summary>
public class ZoneValidator : IModelValidator
{
    public string Name => "Zone Validator";

    public string Description =>
        "Validates HVAC zone assignments and ensures all spaces are properly zoned for HAP.";

    public ValidationResult Validate(Document doc)
    {
        var result = ValidationResult.Create(Name);

        // Get all spaces
        var spaces = new FilteredElementCollector(doc)
            .OfClass(typeof(SpatialElement))
            .OfCategory(BuiltInCategory.OST_MEPSpaces)
            .Cast<Space>()
            .Where(s => s.Area > 0) // Only placed/bounded spaces
            .ToList();

        // Get all zones
        var zones = new FilteredElementCollector(doc)
            .OfClass(typeof(Zone))
            .Cast<Zone>()
            .ToList();

        if (spaces.Count == 0)
        {
            result.Issues.Add(new ValidationIssue
            {
                Message = "No valid spaces found in the model to check zone assignments.",
                Severity = IssueSeverity.Warning,
                Category = "Zones"
            });
            result.UpdateStatus();
            return result;
        }

        // Check for spaces without zone assignments
        CheckUnzonedSpaces(spaces, result);

        // Check for empty zones
        CheckEmptyZones(zones, result);

        // Check for zone naming consistency
        CheckZoneNaming(zones, result);

        result.UpdateStatus();
        return result;
    }

    /// <summary>
    /// Checks for spaces that are not assigned to any HVAC zone.
    /// </summary>
    private static void CheckUnzonedSpaces(List<Space> spaces, ValidationResult result)
    {
        foreach (var space in spaces)
        {
            // Get the zone parameter
            var zone = space.Zone;
            
            if (zone == null || zone.Name == "Default")
            {
                result.Issues.Add(new ValidationIssue
                {
                    ElementId = space.Id,
                    Message = $"Space '{GetSpaceName(space)}' is not assigned to any HVAC zone (or is in the Default zone). " +
                              "HAP requires zone assignments for proper load calculations.",
                    Severity = IssueSeverity.Warning,
                    Category = "Unzoned Spaces"
                });
            }
        }
    }

    /// <summary>
    /// Checks for zones that have no spaces assigned.
    /// </summary>
    private static void CheckEmptyZones(List<Zone> zones, ValidationResult result)
    {
        foreach (var zone in zones)
        {
            var spacesInZone = zone.Spaces;
            
            if (spacesInZone == null || !spacesInZone.Cast<Space>().Any())
            {
                result.Issues.Add(new ValidationIssue
                {
                    ElementId = zone.Id,
                    Message = $"Zone '{zone.Name}' has no spaces assigned. " +
                              "Consider deleting empty zones before HAP export.",
                    Severity = IssueSeverity.Info,
                    Category = "Empty Zones"
                });
            }
        }
    }

    /// <summary>
    /// Checks for zone naming consistency and potential issues.
    /// </summary>
    private static void CheckZoneNaming(List<Zone> zones, ValidationResult result)
    {
        var zoneNames = zones.Select(z => z.Name?.Trim() ?? "").ToList();
        
        // Check for duplicate zone names
        var duplicates = zoneNames
            .Where(n => !string.IsNullOrEmpty(n))
            .GroupBy(n => n)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        foreach (var dupName in duplicates)
        {
            result.Issues.Add(new ValidationIssue
            {
                Message = $"Multiple zones share the name '{dupName}'. " +
                          "Consider using unique zone names for clarity in HAP.",
                Severity = IssueSeverity.Info,
                Category = "Zone Naming"
            });
        }

        // Check for unnamed zones
        var unnamedZones = zones.Where(z => string.IsNullOrWhiteSpace(z.Name)).ToList();
        foreach (var zone in unnamedZones)
        {
            result.Issues.Add(new ValidationIssue
            {
                ElementId = zone.Id,
                Message = $"Zone (ID: {zone.Id.Value}) has no name. " +
                          "Named zones are easier to identify in HAP.",
                Severity = IssueSeverity.Info,
                Category = "Zone Naming"
            });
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
