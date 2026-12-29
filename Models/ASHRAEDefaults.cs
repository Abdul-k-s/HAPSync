namespace HAPSync.Models;

public class ASHRAEDefaults
{
    public double LightingLoad { get; set; } // W/sf
    public double EquipmentLoad { get; set; } // W/sf
    public double PeopleDensity { get; set; } // sf/person
    public double VentilationPerPerson { get; set; } // CFM/person
    public double VentilationPerArea { get; set; } // CFM/sf
}
