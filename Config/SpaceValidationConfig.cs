namespace HAPSync.Config;

/// <summary>
/// Represents a single parameter to check during space validation.
/// </summary>
public class SpaceParameterCheck
{
    public string ParameterName { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public string Description { get; set; } = string.Empty;
    public bool AllowZero { get; set; } = false;
    public double? MinValue { get; set; }
    public double? MaxValue { get; set; }

    public SpaceParameterCheck() { }

    public SpaceParameterCheck(string name, string description, bool enabled = true, bool allowZero = false, double? minValue = null, double? maxValue = null)
    {
        ParameterName = name;
        Description = description;
        IsEnabled = enabled;
        AllowZero = allowZero;
        MinValue = minValue;
        MaxValue = maxValue;
    }
}

/// <summary>
/// Configuration for space validation critical parameters.
/// </summary>
public class SpaceValidationConfig
{
    public List<SpaceParameterCheck> Parameters { get; set; } = [];

    /// <summary>
    /// Creates a default configuration with standard HAP parameters.
    /// </summary>
    public static SpaceValidationConfig CreateDefault()
    {
        return new SpaceValidationConfig
        {
            Parameters =
            [
                new("Condition Type", "Heated/Cooled/Unconditioned", true),
                new("Space Type", "Occupancy schedule mapping", true),
                new("Occupancy", "People count", true),
                new("Lighting Load", "W/sf", true),
                new("Power Load", "Equipment W/sf", true),
                new("Area per Person", "Occupancy density", true),
                new("Plenum", "Plenum space identification", false),
                new("Design Heating Load", "Override value", false),
                new("Design Cooling Load", "Override value", false),
                new("Outdoor Air per Person", "Ventilation requirement", true),
                new("Outdoor Air per Area", "Ventilation requirement", true)
            ]
        };
    }
}
