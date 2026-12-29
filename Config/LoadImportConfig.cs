namespace HAPSync.Config;
using HAPSync.Utils;

public class LoadImportConfig
{
    public string CoolingLoadParameter { get; set; } = "Design Cooling Load";
    public string HeatingLoadParameter { get; set; } = "Design Heating Load";
    public string AirflowParameter { get; set; } = "Design Supply Airflow";

    public LoadUnit CoolingLoadUnit { get; set; } = LoadUnit.MBH;
    public LoadUnit HeatingLoadUnit { get; set; } = LoadUnit.MBH;
    public AirflowUnit AirflowUnit { get; set; } = AirflowUnit.CFM;

    public static LoadImportConfig CreateDefault()
    {
        return new LoadImportConfig
        {
            CoolingLoadParameter = "Design Cooling Load",
            HeatingLoadParameter = "Design Heating Load",
            AirflowParameter = "Design Supply Airflow",
            CoolingLoadUnit = LoadUnit.MBH,
            HeatingLoadUnit = LoadUnit.MBH,
            AirflowUnit = AirflowUnit.CFM
        };
    }
}
