using System;
using System.Collections.Generic;
using HAPSync.Models;

namespace HAPSync.Config;

public class ASHRAEDefaultsConfig
{
    public string StandardEdition { get; set; } = "ASHRAE 90.1-2019 / 62.1-2019";
    public Dictionary<string, ASHRAEDefaults> SpaceTypes { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public static ASHRAEDefaultsConfig CreateDefault() => new()
    {
        StandardEdition = "ASHRAE 90.1-2019 / 62.1-2019",
        SpaceTypes = new Dictionary<string, ASHRAEDefaults>(StringComparer.OrdinalIgnoreCase)
        {
            { "Open Office",     new() { LightingLoad = 0.61, EquipmentLoad = 0.75, PeopleDensity = 200, VentilationPerPerson = 5,   VentilationPerArea = 0.06 } },
            { "Office",          new() { LightingLoad = 0.74, EquipmentLoad = 0.75, PeopleDensity = 200, VentilationPerPerson = 5,   VentilationPerArea = 0.06 } },
            { "Conference Room", new() { LightingLoad = 0.97, EquipmentLoad = 0.50, PeopleDensity = 20,  VentilationPerPerson = 5,   VentilationPerArea = 0.06 } },
            { "Conference",      new() { LightingLoad = 0.97, EquipmentLoad = 0.50, PeopleDensity = 20,  VentilationPerPerson = 5,   VentilationPerArea = 0.06 } },
            { "Meeting",         new() { LightingLoad = 0.97, EquipmentLoad = 0.50, PeopleDensity = 20,  VentilationPerPerson = 5,   VentilationPerArea = 0.06 } },
            { "Classroom",       new() { LightingLoad = 0.71, EquipmentLoad = 0.75, PeopleDensity = 29,  VentilationPerPerson = 10,  VentilationPerArea = 0.12 } },
            { "Training",        new() { LightingLoad = 0.71, EquipmentLoad = 0.75, PeopleDensity = 29,  VentilationPerPerson = 10,  VentilationPerArea = 0.12 } },
            { "Corridor",        new() { LightingLoad = 0.41, EquipmentLoad = 0.00, PeopleDensity = 0,   VentilationPerPerson = 0,   VentilationPerArea = 0.06 } },
            { "Hallway",         new() { LightingLoad = 0.41, EquipmentLoad = 0.00, PeopleDensity = 0,   VentilationPerPerson = 0,   VentilationPerArea = 0.06 } },
            { "Lobby",           new() { LightingLoad = 0.84, EquipmentLoad = 0.10, PeopleDensity = 100, VentilationPerPerson = 5,   VentilationPerArea = 0.06 } },
            { "Reception",       new() { LightingLoad = 0.84, EquipmentLoad = 0.50, PeopleDensity = 33,  VentilationPerPerson = 5,   VentilationPerArea = 0.06 } },
            { "Restroom",        new() { LightingLoad = 0.63, EquipmentLoad = 0.00, PeopleDensity = 0,   VentilationPerPerson = 0,   VentilationPerArea = 0.00 } },
            { "Bathroom",        new() { LightingLoad = 0.63, EquipmentLoad = 0.00, PeopleDensity = 0,   VentilationPerPerson = 0,   VentilationPerArea = 0.00 } },
            { "Break Room",      new() { LightingLoad = 0.59, EquipmentLoad = 1.50, PeopleDensity = 40,  VentilationPerPerson = 5,   VentilationPerArea = 0.06 } },
            { "Dining",          new() { LightingLoad = 0.43, EquipmentLoad = 0.50, PeopleDensity = 15,  VentilationPerPerson = 7.5, VentilationPerArea = 0.18 } },
            { "Cafeteria",       new() { LightingLoad = 0.43, EquipmentLoad = 0.50, PeopleDensity = 10,  VentilationPerPerson = 7.5, VentilationPerArea = 0.18 } },
            { "Kitchen",         new() { LightingLoad = 1.09, EquipmentLoad = 3.00, PeopleDensity = 50,  VentilationPerPerson = 7.5, VentilationPerArea = 0.18 } },
            { "Laboratory",      new() { LightingLoad = 1.33, EquipmentLoad = 2.00, PeopleDensity = 40,  VentilationPerPerson = 10,  VentilationPerArea = 0.18 } },
            { "Data Center",     new() { LightingLoad = 0.69, EquipmentLoad = 20.0, PeopleDensity = 0,   VentilationPerPerson = 0,   VentilationPerArea = 0.06 } },
            { "Server",          new() { LightingLoad = 0.69, EquipmentLoad = 15.0, PeopleDensity = 0,   VentilationPerPerson = 0,   VentilationPerArea = 0.06 } },
            { "Electrical",      new() { LightingLoad = 0.43, EquipmentLoad = 0.50, PeopleDensity = 0,   VentilationPerPerson = 0,   VentilationPerArea = 0.06 } },
            { "Mechanical",      new() { LightingLoad = 0.43, EquipmentLoad = 0.25, PeopleDensity = 0,   VentilationPerPerson = 0,   VentilationPerArea = 0.06 } },
            { "Storage",         new() { LightingLoad = 0.38, EquipmentLoad = 0.00, PeopleDensity = 0,   VentilationPerPerson = 0,   VentilationPerArea = 0.12 } },
            { "Retail",          new() { LightingLoad = 1.05, EquipmentLoad = 0.50, PeopleDensity = 67,  VentilationPerPerson = 7.5, VentilationPerArea = 0.12 } },
            { "Warehouse",       new() { LightingLoad = 0.45, EquipmentLoad = 0.25, PeopleDensity = 0,   VentilationPerPerson = 0,   VentilationPerArea = 0.06 } },
            { "Stair",           new() { LightingLoad = 0.49, EquipmentLoad = 0.00, PeopleDensity = 0,   VentilationPerPerson = 0,   VentilationPerArea = 0.06 } }
        }
    };
}
