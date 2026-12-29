namespace HAPSync.Models;

public class HAPLoadData
{
    public string SpaceName { get; set; } = string.Empty;
    public string SpaceNumber { get; set; } = string.Empty;
    public string GbXmlId { get; set; } = string.Empty;
    public double CoolingLoad { get; set; } // Watts or Btu/h
    public double HeatingLoad { get; set; }
    public double Airflow { get; set; } // L/s or CFM
}
