using System;
using Autodesk.Revit.DB;

namespace HAPSync.Utils;

public enum LoadUnit { BtuPerHour, MBH, Tons, kW, W }
public enum AirflowUnit { CFM, LitersPerSecond }

public static class UnitConverter
{
    private const double MetersPerFoot = 0.3048;
    private const double SquareMetersPerSquareFoot = MetersPerFoot * MetersPerFoot;
    private const double CubicMetersPerCubicFoot = MetersPerFoot * MetersPerFoot * MetersPerFoot;
    private const double WattsPerBtuPerHour = 0.2930710701722222;
    private const double BtuPerHourPerMbh = 1000.0;
    private const double BtuPerHourPerTon = 12000.0;

    // Pure math helpers (Revit-independent for unit testing)
    public static double LoadToWatts(double value, LoadUnit unit) => unit switch
    {
        LoadUnit.W => value,
        LoadUnit.kW => value * 1000.0,
        LoadUnit.BtuPerHour => value * WattsPerBtuPerHour,
        LoadUnit.MBH => value * BtuPerHourPerMbh * WattsPerBtuPerHour,
        LoadUnit.Tons => value * BtuPerHourPerTon * WattsPerBtuPerHour,
        _ => value
    };

    public static double WattsToLoad(double watts, LoadUnit unit) => unit switch
    {
        LoadUnit.W => watts,
        LoadUnit.kW => watts / 1000.0,
        LoadUnit.BtuPerHour => watts / WattsPerBtuPerHour,
        LoadUnit.MBH => watts / (BtuPerHourPerMbh * WattsPerBtuPerHour),
        LoadUnit.Tons => watts / (BtuPerHourPerTon * WattsPerBtuPerHour),
        _ => watts
    };

    public static double ConvertLoadToRevitInternalMath(double value, LoadUnit unit)
        => LoadToWatts(value, unit) / SquareMetersPerSquareFoot;

    public static double ConvertLoadFromRevitInternalMath(double internalValue, LoadUnit unit)
        => WattsToLoad(internalValue * SquareMetersPerSquareFoot, unit);

    public static double ConvertAirflowToRevitInternalMath(double value, AirflowUnit unit) => unit switch
    {
        AirflowUnit.CFM => value / 60.0,
        AirflowUnit.LitersPerSecond => (value * 0.001) / CubicMetersPerCubicFoot,
        _ => value
    };

    public static double ConvertAirflowFromRevitInternalMath(double internalValue, AirflowUnit unit) => unit switch
    {
        AirflowUnit.CFM => internalValue * 60.0,
        AirflowUnit.LitersPerSecond => (internalValue * CubicMetersPerCubicFoot) * 1000.0,
        _ => internalValue
    };

    public static double ComputeRelativeDifference(double oldValue, double newValue)
    {
        double diff = Math.Abs(oldValue - newValue);
        if (Math.Abs(oldValue) < 1e-9) return diff > 1e-9 ? 1.0 : 0.0;
        return diff / Math.Abs(oldValue);
    }

    public static bool IsSignificantChange(double oldValue, double newValue, double relativeTolerance = 0.005, double minAbsoluteFloor = 1e-4)
    {
        double diff = Math.Abs(oldValue - newValue);
        if (diff <= minAbsoluteFloor) return false;
        if (Math.Abs(oldValue) <= minAbsoluteFloor) return true;
        return (diff / Math.Abs(oldValue)) > relativeTolerance;
    }

    public static double ConvertToInternalLoad(double value, LoadUnit unit)
    {
        return unit switch
        {
            LoadUnit.BtuPerHour => UnitUtils.ConvertToInternalUnits(value, UnitTypeId.BritishThermalUnitsPerHour),
            LoadUnit.MBH => UnitUtils.ConvertToInternalUnits(value * 1000.0, UnitTypeId.BritishThermalUnitsPerHour),
            LoadUnit.Tons => UnitUtils.ConvertToInternalUnits(value * 12000.0, UnitTypeId.BritishThermalUnitsPerHour),
            LoadUnit.kW => UnitUtils.ConvertToInternalUnits(value, UnitTypeId.Kilowatts),
            LoadUnit.W => UnitUtils.ConvertToInternalUnits(value, UnitTypeId.Watts),
            _ => value
        };
    }

    public static double ConvertFromInternalLoad(double value, LoadUnit unit)
    {
        return unit switch
        {
            LoadUnit.BtuPerHour => UnitUtils.ConvertFromInternalUnits(value, UnitTypeId.BritishThermalUnitsPerHour),
            LoadUnit.MBH => UnitUtils.ConvertFromInternalUnits(value, UnitTypeId.BritishThermalUnitsPerHour) / 1000.0,
            LoadUnit.Tons => UnitUtils.ConvertFromInternalUnits(value, UnitTypeId.BritishThermalUnitsPerHour) / 12000.0,
            LoadUnit.kW => UnitUtils.ConvertFromInternalUnits(value, UnitTypeId.Kilowatts),
            LoadUnit.W => UnitUtils.ConvertFromInternalUnits(value, UnitTypeId.Watts),
            _ => value
        };
    }

    public static double ConvertToInternalAirflow(double value, AirflowUnit unit)
    {
        return unit switch
        {
            AirflowUnit.CFM => UnitUtils.ConvertToInternalUnits(value, UnitTypeId.CubicFeetPerMinute),
            AirflowUnit.LitersPerSecond => UnitUtils.ConvertToInternalUnits(value, UnitTypeId.LitersPerSecond),
            _ => value
        };
    }

    public static double ConvertFromInternalAirflow(double value, AirflowUnit unit)
    {
        return unit switch
        {
            AirflowUnit.CFM => UnitUtils.ConvertFromInternalUnits(value, UnitTypeId.CubicFeetPerMinute),
            AirflowUnit.LitersPerSecond => UnitUtils.ConvertFromInternalUnits(value, UnitTypeId.LitersPerSecond),
            _ => value
        };
    }
}
