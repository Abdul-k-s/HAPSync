using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;

namespace HAPSync.Validators;

/// <summary>
/// Validates plenum spaces in the Revit model for HAP export compatibility.
/// HAP handles plenums differently - they need to be properly identified and separated.
/// </summary>
public class PlenumValidator : IModelValidator
{
    public string Name => "Plenum Validator";

    public string Description =>
        "Validates plenum spaces are properly identified and configured for HAP export.";

    // Common plenum-indicating keywords in space names/types
    private static readonly string[] PlenumKeywords = 
    [
        "plenum", "ceiling plenum", "floor plenum", "return plenum",
        "supply plenum", "attic", "interstitial"
    ];

    public ValidationResult Validate(Document doc)
    {
        var result = ValidationResult.Create(Name);

        var spaces = new FilteredElementCollector(doc)
            .OfClass(typeof(SpatialElement))
            .OfCategory(BuiltInCategory.OST_MEPSpaces)
            .Cast<Space>()
            .Where(s => s.Area > 0)
            .ToList();

        if (spaces.Count == 0)
        {
            result.UpdateStatus();
            return result;
        }

        // Check for plenum identification
        CheckPlenumIdentification(spaces, result);

        // Check for plenum separation from occupied spaces
        CheckPlenumZoneSeparation(spaces, result);

        // Check ceiling plenum heights
        CheckPlenumHeights(spaces, result);

        result.UpdateStatus();
        return result;
    }

    /// <summary>
    /// Checks if potential plenum spaces are properly marked as plenums.
    /// </summary>
    private static void CheckPlenumIdentification(List<Space> spaces, ValidationResult result)
    {
        foreach (var space in spaces)
        {
            string spaceName = (space.Name ?? "").ToLowerInvariant();
            bool nameIndicatesPlenum = PlenumKeywords.Any(k => spaceName.Contains(k));

            // Check if marked as plenum via the Plenum parameter or condition type
            bool isMarkedAsPlenum = IsPlenumSpace(space);

            // Name suggests plenum but not marked as such
            if (nameIndicatesPlenum && !isMarkedAsPlenum)
            {
                result.Issues.Add(new ValidationIssue
                {
                    ElementId = space.Id,
                    Message = $"Space '{GetSpaceName(space)}' appears to be a plenum based on its name, " +
                              "but may not be marked as a plenum space. Verify the Condition Type parameter.",
                    Severity = IssueSeverity.Warning,
                    Category = "Plenum Identification"
                });
            }

            // Marked as plenum but name doesn't indicate it (info only)
            if (isMarkedAsPlenum && !nameIndicatesPlenum)
            {
                result.Issues.Add(new ValidationIssue
                {
                    ElementId = space.Id,
                    Message = $"Space '{GetSpaceName(space)}' is marked as a plenum. " +
                              "Verify this is intentional.",
                    Severity = IssueSeverity.Info,
                    Category = "Plenum Identification"
                });
            }
        }
    }

    /// <summary>
    /// Checks that plenum spaces are in separate zones from occupied spaces.
    /// </summary>
    private static void CheckPlenumZoneSeparation(List<Space> spaces, ValidationResult result)
    {
        // Group spaces by zone
        var zoneGroups = spaces
            .Where(s => s.Zone != null)
            .GroupBy(s => s.Zone!.Id)
            .ToList();

        foreach (var zoneGroup in zoneGroups)
        {
            var spacesInZone = zoneGroup.ToList();
            
            // Check if zone contains both plenum and non-plenum spaces
            var plenumSpaces = spacesInZone.Where(s => IsPlenumSpace(s)).ToList();
            var occupiedSpaces = spacesInZone.Where(s => !IsPlenumSpace(s)).ToList();

            if (plenumSpaces.Count > 0 && occupiedSpaces.Count > 0)
            {
                var zoneName = spacesInZone.First().Zone?.Name ?? "Unknown";
                result.Issues.Add(new ValidationIssue
                {
                    Message = $"Zone '{zoneName}' contains both plenum and occupied spaces. " +
                              "HAP typically requires plenum spaces in separate zones. " +
                              $"Plenum spaces: {string.Join(", ", plenumSpaces.Select(GetSpaceName))}",
                    Severity = IssueSeverity.Warning,
                    Category = "Plenum Zone Separation"
                });
            }
        }
    }

    /// <summary>
    /// Checks plenum space heights for reasonable values.
    /// </summary>
    private static void CheckPlenumHeights(List<Space> spaces, ValidationResult result)
    {
        const double minPlenumHeight = 0.5;   // 6 inches in feet
        const double maxPlenumHeight = 15.0;  // 15 feet

        var plenumSpaces = spaces.Where(IsPlenumSpace).ToList();

        foreach (var space in plenumSpaces)
        {
            // Calculate height from volume and area
            if (space.Area > 0)
            {
                double height = space.Volume / space.Area;

                if (height < minPlenumHeight)
                {
                    result.Issues.Add(new ValidationIssue
                    {
                        ElementId = space.Id,
                        Message = $"Plenum space '{GetSpaceName(space)}' has very low height " +
                                  $"({height:F2} ft). Verify boundaries are correct.",
                        Severity = IssueSeverity.Warning,
                        Category = "Plenum Heights"
                    });
                }
                else if (height > maxPlenumHeight)
                {
                    result.Issues.Add(new ValidationIssue
                    {
                        ElementId = space.Id,
                        Message = $"Plenum space '{GetSpaceName(space)}' has unusually large height " +
                                  $"({height:F2} ft). Verify this is correct.",
                        Severity = IssueSeverity.Info,
                        Category = "Plenum Heights"
                    });
                }
            }
        }
    }

    private static bool IsPlenumSpace(Space space)
    {
        // Check "Condition Type" parameter - plenum is typically indicated here
        var conditionTypeParam = space.LookupParameter("Condition Type");
        if (conditionTypeParam != null && conditionTypeParam.HasValue)
        {
            string conditionType = conditionTypeParam.AsValueString()?.ToLowerInvariant() ?? "";
            if (conditionType.Contains("plenum"))
                return true;
        }

        // Also check name as fallback
        string spaceName = (space.Name ?? "").ToLowerInvariant();
        return PlenumKeywords.Any(k => spaceName.Contains(k));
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
