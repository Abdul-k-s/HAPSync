using System;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Analysis;

namespace HAPSync.Validators;

/// <summary>
/// Validates project site location, coordinates, true north orientation,
/// and Energy Settings weather configuration for Carrier HAP.
/// </summary>
public class LocationWeatherValidator : IModelValidator
{
    public string Name => "Location & Weather Validator";

    public string Description =>
        "Validates project latitude/longitude, site name, true north orientation, and Energy Settings.";

    // Revit default template site is Boston, MA (~42.358°, -71.060°)
    private const double DefaultBostonLatDeg = 42.358;
    private const double DefaultBostonLonDeg = -71.060;

    public ValidationResult Validate(Document doc)
    {
        var result = ValidationResult.Create(Name);

        CheckSiteLocation(doc, result);
        CheckTrueNorth(doc, result);
        CheckWeatherSettings(doc, result);

        result.UpdateStatus();
        return result;
    }

    private static void CheckSiteLocation(Document doc, ValidationResult result)
    {
        var site = doc.SiteLocation;
        if (site == null)
        {
            result.Issues.Add(new ValidationIssue
            {
                Message = "Project SiteLocation is missing. Set project location before exporting to HAP.",
                Severity = IssueSeverity.Error,
                Category = "Site Location"
            });
            return;
        }

        double latDeg = site.Latitude * (180.0 / Math.PI);
        double lonDeg = site.Longitude * (180.0 / Math.PI);

        if (Math.Abs(latDeg) < 0.001 && Math.Abs(lonDeg) < 0.001)
        {
            result.Issues.Add(new ValidationIssue
            {
                Message = "Project coordinates are at (0°, 0°). Set the actual building location in Manage -> Location.",
                Severity = IssueSeverity.Error,
                Category = "Site Location"
            });
        }
        else if (Math.Abs(latDeg - DefaultBostonLatDeg) < 0.05 && Math.Abs(lonDeg - DefaultBostonLonDeg) < 0.05)
        {
            result.Issues.Add(new ValidationIssue
            {
                Message = $"Project coordinates ({latDeg:F3}°, {lonDeg:F3}°) match Revit's default Boston template site. Verify this is the actual project location.",
                Severity = IssueSeverity.Warning,
                Category = "Site Location"
            });
        }

        string placeName = site.PlaceName ?? "";
        if (string.IsNullOrWhiteSpace(placeName) ||
            placeName.Contains("Default", StringComparison.OrdinalIgnoreCase) ||
            placeName.Contains("Boston, MA", StringComparison.OrdinalIgnoreCase))
        {
            result.Issues.Add(new ValidationIssue
            {
                Message = $"Site Place Name is '{(string.IsNullOrWhiteSpace(placeName) ? "<empty>" : placeName)}'. Verify weather city/location matches the project.",
                Severity = IssueSeverity.Warning,
                Category = "Site Location"
            });
        }
    }

    private static void CheckTrueNorth(Document doc, ValidationResult result)
    {
        try
        {
            var projectLocation = doc.ActiveProjectLocation;
            if (projectLocation == null) return;

            var pos = projectLocation.GetProjectPosition(XYZ.Zero);
            double angleDeg = pos.Angle * (180.0 / Math.PI);

            if (Math.Abs(angleDeg) < 0.01)
            {
                result.Issues.Add(new ValidationIssue
                {
                    Message = "True North angle is 0.0°. Confirm building solar orientation is verified for HAP solar gain calculations.",
                    Severity = IssueSeverity.Info,
                    Category = "Building Orientation"
                });
            }
        }
        catch
        {
            result.Issues.Add(new ValidationIssue
            {
                Message = "Could not read ActiveProjectLocation true north angle.",
                Severity = IssueSeverity.Info,
                Category = "Building Orientation"
            });
        }
    }

    private static void CheckWeatherSettings(Document doc, ValidationResult result)
    {
        try
        {
            var energySettings = EnergyDataSettings.GetFromDocument(doc);
            if (energySettings == null)
            {
                result.Issues.Add(new ValidationIssue
                {
                    Message = "Energy Settings are not initialized. Configure Location and Ground Plane in Energy Settings.",
                    Severity = IssueSeverity.Warning,
                    Category = "Weather Settings"
                });
                return;
            }

            if (energySettings.GroundPlane == ElementId.InvalidElementId)
            {
                result.Issues.Add(new ValidationIssue
                {
                    Message = "Ground Plane is not set in Energy Settings. Underground/slab surfaces may export inaccurately to HAP.",
                    Severity = IssueSeverity.Warning,
                    Category = "Weather Settings"
                });
            }
        }
        catch
        {
            result.Issues.Add(new ValidationIssue
            {
                Message = "Could not inspect Energy Settings weather/ground plane configuration.",
                Severity = IssueSeverity.Info,
                Category = "Weather Settings"
            });
        }
    }
}
