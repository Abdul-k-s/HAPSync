using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;
using HAPSync.Config;

namespace HAPSync.Validators;

/// <summary>
/// Validates spaces in the Revit model for HAP export compatibility.
/// Checks for unbounded spaces, spaces without volume, unplaced spaces,
/// and redundant/overlapping spaces.
/// </summary>
public class SpaceValidator : IModelValidator
{
    public string Name => "Space Validator";

    public string Description => 
        "Validates spaces for proper boundaries, volume, placement, and checks for redundant spaces.";

    public ValidationResult Validate(Document doc)
    {
        var result = ValidationResult.Create(Name);

        // Get all spaces in the document
        var spaces = new FilteredElementCollector(doc)
            .OfClass(typeof(SpatialElement))
            .OfCategory(BuiltInCategory.OST_MEPSpaces)
            .Cast<Space>()
            .ToList();

        if (spaces.Count == 0)
        {
            result.Issues.Add(new ValidationIssue
            {
                Message = "No spaces found in the model. HAP requires spaces for load calculations.",
                Severity = IssueSeverity.Warning,
                Category = "Spaces"
            });
            result.UpdateStatus();
            return result;
        }

        // Run all space checks
        CheckUnboundedSpaces(spaces, result);
        CheckSpacesWithoutVolume(spaces, result);
        CheckUnplacedSpaces(spaces, result);
        CheckRedundantSpaces(spaces, result);
        CheckCriticalParameters(spaces, result);

        result.UpdateStatus();
        return result;
    }

    /// <summary>
    /// Checks for spaces that are not properly bounded (Area = 0 or not enclosed).
    /// </summary>
    private static void CheckUnboundedSpaces(List<Space> spaces, ValidationResult result)
    {
        foreach (var space in spaces)
        {
            // Skip unplaced spaces - they're handled separately
            if (space.Location == null)
                continue;

            // Check if space has zero area (unbounded)
            double area = space.Area;
            if (area <= 0)
            {
                result.Issues.Add(new ValidationIssue
                {
                    ElementId = space.Id,
                    Message = $"Space '{GetSpaceName(space)}' is unbounded (Area = 0). " +
                              "Ensure room-bounding elements fully enclose the space.",
                    Severity = IssueSeverity.Error,
                    Category = "Unbounded Spaces"
                });
            }
        }
    }

    /// <summary>
    /// Checks for spaces that have zero or negligible volume.
    /// </summary>
    private static void CheckSpacesWithoutVolume(List<Space> spaces, ValidationResult result)
    {
        const double volumeTolerance = 0.001; // cubic feet

        foreach (var space in spaces)
        {
            // Skip unplaced spaces
            if (space.Location == null)
                continue;

            // Skip already flagged unbounded spaces
            if (space.Area <= 0)
                continue;

            double volume = space.Volume;
            if (volume < volumeTolerance)
            {
                result.Issues.Add(new ValidationIssue
                {
                    ElementId = space.Id,
                    Message = $"Space '{GetSpaceName(space)}' has no volume. " +
                              "Check that the space has proper upper and lower boundaries.",
                    Severity = IssueSeverity.Error,
                    Category = "Zero Volume Spaces"
                });
            }
        }
    }

    /// <summary>
    /// Checks for spaces that are not placed in the model.
    /// </summary>
    private static void CheckUnplacedSpaces(List<Space> spaces, ValidationResult result)
    {
        foreach (var space in spaces)
        {
            if (space.Location == null || !space.IsPointInSpace(GetSpacePoint(space)))
            {
                // Check using Area property as fallback
                if (space.Area <= 0 && space.Location == null)
                {
                    result.Issues.Add(new ValidationIssue
                    {
                        ElementId = space.Id,
                        Message = $"Space '{GetSpaceName(space)}' is not placed in the model.",
                        Severity = IssueSeverity.Warning,
                        Category = "Unplaced Spaces"
                    });
                }
            }
        }
    }

    /// <summary>
    /// Checks for redundant/overlapping spaces grouped by level to avoid O(n²) across floors.
    /// </summary>
    private static void CheckRedundantSpaces(List<Space> spaces, ValidationResult result)
    {
        var levelGroups = spaces
            .Where(s => s.Location is LocationPoint && s.Area > 0)
            .GroupBy(s => s.LevelId);

        foreach (var group in levelGroups)
        {
            var levelSpaces = group.ToList();
            var checkedPairs = new HashSet<(long, long)>();

            for (int i = 0; i < levelSpaces.Count; i++)
            {
                var space1 = levelSpaces[i];
                var point1 = ((LocationPoint)space1.Location!).Point;

                for (int j = i + 1; j < levelSpaces.Count; j++)
                {
                    var space2 = levelSpaces[j];
                    var point2 = ((LocationPoint)space2.Location!).Point;

                    var pairKey = space1.Id.Value < space2.Id.Value
                        ? (space1.Id.Value, space2.Id.Value)
                        : (space2.Id.Value, space1.Id.Value);

                    if (!checkedPairs.Add(pairKey)) continue;

                    bool overlaps = space1.IsPointInSpace(point2) || space2.IsPointInSpace(point1) || point1.DistanceTo(point2) < 1.0;
                    if (overlaps)
                    {
                        result.Issues.Add(new ValidationIssue
                        {
                            ElementId = space1.Id,
                            Message = $"Space '{GetSpaceName(space1)}' overlaps or is redundant with " +
                                      $"space '{GetSpaceName(space2)}' on the same level.",
                            Severity = IssueSeverity.Warning,
                            Category = "Redundant Spaces"
                        });
                    }
                }
            }
        }
    }

    /// <summary>
    /// Checks spaces for missing critical parameters based on user configuration.
    /// </summary>
    private static void CheckCriticalParameters(List<Space> spaces, ValidationResult result)
    {
        var config = SpaceValidationConfigManager.Load();
        var enabledParams = config.Parameters.Where(p => p.IsEnabled).ToList();

        if (enabledParams.Count == 0)
            return;

        // Only check placed/bounded spaces
        var validSpaces = spaces.Where(s => s.Area > 0).ToList();

        foreach (var space in validSpaces)
        {
            foreach (var paramCheck in enabledParams)
            {
                var param = space.LookupParameter(paramCheck.ParameterName);

                if (!HasValidValue(param, paramCheck.AllowZero))
                {
                    result.Issues.Add(new ValidationIssue
                    {
                        ElementId = space.Id,
                        Message = $"Space '{GetSpaceName(space)}' is missing required parameter '{paramCheck.ParameterName}'.",
                        Severity = IssueSeverity.Warning,
                        Category = "Missing Parameters"
                    });
                }
                else if (param != null && param.StorageType == StorageType.Double)
                {
                    double val = param.AsDouble();
                    if ((paramCheck.MinValue.HasValue && val < paramCheck.MinValue.Value) ||
                        (paramCheck.MaxValue.HasValue && val > paramCheck.MaxValue.Value) ||
                        val < 0)
                    {
                        result.Issues.Add(new ValidationIssue
                        {
                            ElementId = space.Id,
                            Message = $"Space '{GetSpaceName(space)}' has an out-of-range value ({val:F3}) for '{paramCheck.ParameterName}'.",
                            Severity = IssueSeverity.Warning,
                            Category = "Parameter Range"
                        });
                    }
                }
            }
        }
    }

    /// <summary>
    /// Checks if a parameter has a valid (non-empty, non-default) value.
    /// </summary>
    private static bool HasValidValue(Parameter? param, bool allowZero = false)
    {
        if (param == null || !param.HasValue)
            return false;

        return param.StorageType switch
        {
            StorageType.String => !string.IsNullOrWhiteSpace(param.AsString()),
            StorageType.Integer => true,
            StorageType.Double => allowZero || param.AsDouble() != 0,
            StorageType.ElementId => param.AsElementId() != ElementId.InvalidElementId,
            _ => false
        };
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

    private static XYZ GetSpacePoint(Space space)
    {
        if (space.Location is LocationPoint locPoint)
            return locPoint.Point;
        
        return XYZ.Zero;
    }
}