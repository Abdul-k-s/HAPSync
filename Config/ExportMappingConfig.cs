namespace HAPSync.Config;

/// <summary>
/// Configuration for exporting and mapping data to Carrier HAP gbXML.
/// </summary>
public class ExportMappingConfig
{
    // Key: Revit Surface Type (e.g. "exteriorwall", "roof")
    // Value: HAP-friendly construction ID
    public Dictionary<string, string> DefaultConstructions { get; set; } = new();

    // Key: Revit Space Type
    // Value: HAP Space Type
    public Dictionary<string, string> SpaceTypeMappings { get; set; } = new();

    public static ExportMappingConfig CreateDefault()
    {
        return new ExportMappingConfig
        {
            DefaultConstructions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "ExteriorWall", "wall" },
                { "Roof", "roof" },
                { "InteriorWall", "wall" },
                { "InteriorFloor", "floor" },
                { "ExteriorFloor", "floor" },
                { "SlabOnGrade", "slab" },
                { "UndergroundWall", "wall" },
                { "UndergroundSlab", "slab" }
            },
            SpaceTypeMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Open Office", "OfficeOpenPlan" },
                { "Office", "OfficeEnclosed" },
                { "Conference", "ConferenceMeetingOrMultipurpose" },
                { "Meeting", "ConferenceMeetingOrMultipurpose" },
                { "Corridor", "CorridorOrTransition" },
                { "Hallway", "CorridorOrTransition" },
                { "Lobby", "Lobby" },
                { "Restroom", "Restrooms" },
                { "Bathroom", "Restrooms" },
                { "Storage", "ActiveStorage" },
                { "Mechanical", "ElectricalOrMechanical" },
                { "Electrical", "ElectricalOrMechanical" },
                { "Data Center", "DataCenter" },
                { "Server", "ServerRoom" },
                { "Kitchen", "FoodPreparation" },
                { "Break Room", "LoungeOrRecreation" },
                { "Break", "LoungeOrRecreation" },
                { "Cafeteria", "DiningArea" },
                { "Dining", "DiningArea" },
                { "Classroom", "ClassroomOrLectureOrTraining" },
                { "Training", "ClassroomOrLectureOrTraining" },
                { "Laboratory", "Laboratory" },
                { "Lab", "Laboratory" },
                { "Retail", "Retail" },
                { "Warehouse", "Warehouse" },
                { "Plenum", "Plenum" }
            }
        };
    }

    public static readonly HashSet<string> ValidGbXmlSpaceTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "ActiveStorage", "ClassroomOrLectureOrTraining", "Classroom",
        "ConferenceMeetingOrMultipurpose", "ConferenceRoom", "CorridorOrTransition", "Corridor",
        "DataCenter", "DiningArea", "ElectricalOrMechanical", "ElectricalMechanical",
        "FoodPreparation", "InactiveStorage", "Kitchen", "Laboratory", "Lobby",
        "LoungeOrRecreation", "BreakRoom", "Mechanical", "OfficeEnclosed", "OfficeOpenPlan",
        "Plenum", "Restrooms", "Restroom", "Retail", "ServerRoom", "Stairway", "Storage", "Warehouse"
    };
}

