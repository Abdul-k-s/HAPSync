using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.UI;
using HAPSync.Models;
using HAPSync.Dialogs;
using HAPSync.Config;
using HAPSync.Reports;
using HAPSync.Utils;
using TaskDialog = Autodesk.Revit.UI.TaskDialog;
using TaskDialogResult = Autodesk.Revit.UI.TaskDialogResult;

namespace HAPSync.Commands;

[Transaction(TransactionMode.Manual)]
public class ApplyASHRAEDefaultsCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var uidoc = commandData.Application.ActiveUIDocument;
        if (uidoc == null) { TaskDialog.Show("HAPSync", "Please open a document first."); return Result.Cancelled; }
        var doc = uidoc.Document;

        var config = ASHRAEDefaultsProvider.LoadConfig();
        var spaces = new FilteredElementCollector(doc)
            .OfCategory(BuiltInCategory.OST_MEPSpaces)
            .WhereElementIsNotElementType()
            .OfType<Space>()
            .Where(s => s.Area > 0)
            .ToList();

        var proposedActions = new List<ProposedAction>();

        foreach (var space in spaces)
        {
            string spaceTypeStr = space.SpaceType.ToString();
            if (spaceTypeStr == "NoSpaceType" || spaceTypeStr == "Default" || string.IsNullOrWhiteSpace(spaceTypeStr))
                spaceTypeStr = space.Name ?? "";

            var defaults = ASHRAEDefaultsProvider.GetDefaults(spaceTypeStr, config);
            if (defaults == null) continue;

            var spaceName = $"{space.Number} - {space.Name}";
            var paramLight = space.get_Parameter(BuiltInParameter.ROOM_DESIGN_LIGHTING_LOAD_PARAM);
            var paramPower = space.get_Parameter(BuiltInParameter.ROOM_DESIGN_POWER_LOAD_PARAM);

            CheckAndProposeLoadParam(paramLight, defaults.LightingLoad * space.Area, spaceName, "Lighting Load", proposedActions, space);
            CheckAndProposeLoadParam(paramPower, defaults.EquipmentLoad * space.Area, spaceName, "Equipment Load", proposedActions, space);

            if (defaults.PeopleDensity > 0)
                CheckAndProposeScalarParam(space.LookupParameter("Area per Person"), defaults.PeopleDensity, spaceName, "Area per Person", "ft²/person", proposedActions, space);

            if (defaults.VentilationPerPerson > 0)
                CheckAndProposeAirflowParam(space.LookupParameter("Outdoor Air per Person"), defaults.VentilationPerPerson, spaceName, "Outdoor Air per Person", proposedActions, space);

            if (defaults.VentilationPerArea > 0)
                CheckAndProposeOaPerAreaParam(space.LookupParameter("Outdoor Air per Area"), defaults.VentilationPerArea, spaceName, proposedActions, space);
        }

        if (!proposedActions.Any())
        {
            TaskDialog.Show("Result", $"All spaces match {config.StandardEdition} defaults or no matching space types found.");
            return Result.Succeeded;
        }

        var dialog = new ReviewActionsDialog(proposedActions, doc);
        if (dialog.ShowDialog() != true) return Result.Cancelled;

        var toApply = proposedActions.Where(a => a.IsApproved && a.HasExecutableAction).ToList();
        if (!toApply.Any()) return Result.Succeeded;

        int successCount = 0, failCount = 0;
        using (var t = new Transaction(doc, "Apply ASHRAE Defaults"))
        {
            t.Start();
            foreach (var a in toApply)
            {
                try
                {
                    if (a.Execute()) successCount++;
                    else { failCount++; HAPSyncLogger.LogWarning(nameof(ApplyASHRAEDefaultsCommand), $"Set returned false for {a.ElementName} ({a.Description})."); }
                }
                catch (Exception ex) { failCount++; HAPSyncLogger.LogError(nameof(ApplyASHRAEDefaultsCommand), $"Failed {a.Description} on {a.ElementName}.", ex); }
            }
            t.Commit();
        }

        var summary = new TaskDialog("ASHRAE Defaults Applied") { MainInstruction = $"Applied {successCount} default(s) ({config.StandardEdition}). Failed: {failCount}", TitleAutoPrefix = false };
        summary.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "View Actions Report", "Save and open an HTML audit report");
        summary.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Close");
        if (summary.Show() == TaskDialogResult.CommandLink1)
        {
            string reportPath = HtmlReportGenerator.SaveActionsReport(doc, proposedActions, "ASHRAE Defaults Report");
            Process.Start(new ProcessStartInfo { FileName = reportPath, UseShellExecute = true });
        }
        return Result.Succeeded;
    }



    private static void CheckAndProposeLoadParam(Parameter? param, double displayWatts, string spaceName, string desc, List<ProposedAction> actions, Space space)
    {
        if (param == null || param.IsReadOnly) return;
        double internalTarget = UnitConverter.ConvertToInternalLoad(displayWatts, LoadUnit.W);
        double currentWatts = UnitConverter.ConvertFromInternalLoad(param.AsDouble(), LoadUnit.W);

        if (UnitConverter.IsSignificantChange(currentWatts, displayWatts))
        {
            bool isZero = currentWatts < 0.0001;
            actions.Add(new ProposedAction
            {
                Category = "Internal Load", ElementName = spaceName, RevitElementId = space.Id.Value,
                Description = $"Apply {desc} ({displayWatts:F2} W)",
                OldValue = $"{currentWatts:F2} W", NewValue = $"{displayWatts:F2} W",
                NeedsReview = !isZero, IsApproved = isZero,
                ApplyActionWithResult = () => param.Set(internalTarget)
            });
        }
    }

    private static void CheckAndProposeScalarParam(Parameter? param, double targetVal, string spaceName, string desc, string unitStr, List<ProposedAction> actions, Space space)
    {
        if (param == null || param.IsReadOnly || param.StorageType != StorageType.Double) return;
        double currentVal = param.AsDouble();
        if (UnitConverter.IsSignificantChange(currentVal, targetVal))
        {
            bool isZero = currentVal < 0.0001;
            actions.Add(new ProposedAction
            {
                Category = "Occupancy", ElementName = spaceName, RevitElementId = space.Id.Value,
                Description = $"Apply {desc} ({targetVal:F2} {unitStr})",
                OldValue = $"{currentVal:F2} {unitStr}", NewValue = $"{targetVal:F2} {unitStr}",
                NeedsReview = !isZero, IsApproved = isZero,
                ApplyActionWithResult = () => param.Set(targetVal)
            });
        }
    }

    private static void CheckAndProposeAirflowParam(Parameter? param, double cfmPerPerson, string spaceName, string desc, List<ProposedAction> actions, Space space)
    {
        if (param == null || param.IsReadOnly || param.StorageType != StorageType.Double) return;
        double internalTarget = UnitConverter.ConvertToInternalAirflow(cfmPerPerson, AirflowUnit.CFM);
        double currentVal = UnitConverter.ConvertFromInternalAirflow(param.AsDouble(), AirflowUnit.CFM);
        if (UnitConverter.IsSignificantChange(currentVal, cfmPerPerson))
        {
            bool isZero = currentVal < 0.0001;
            actions.Add(new ProposedAction
            {
                Category = "Ventilation", ElementName = spaceName, RevitElementId = space.Id.Value,
                Description = $"Apply {desc} ({cfmPerPerson:F2} CFM/person)",
                OldValue = $"{currentVal:F2} CFM/person", NewValue = $"{cfmPerPerson:F2} CFM/person",
                NeedsReview = !isZero, IsApproved = isZero,
                ApplyActionWithResult = () => param.Set(internalTarget)
            });
        }
    }

    private static void CheckAndProposeOaPerAreaParam(Parameter? param, double cfmPerSqFt, string spaceName, List<ProposedAction> actions, Space space)
    {
        if (param == null || param.IsReadOnly || param.StorageType != StorageType.Double) return;
        double internalTarget = cfmPerSqFt / 60.0;
        double currentCfmPerSqFt = param.AsDouble() * 60.0;
        if (UnitConverter.IsSignificantChange(currentCfmPerSqFt, cfmPerSqFt))
        {
            bool isZero = currentCfmPerSqFt < 0.0001;
            actions.Add(new ProposedAction
            {
                Category = "Ventilation", ElementName = spaceName, RevitElementId = space.Id.Value,
                Description = $"Apply Outdoor Air per Area ({cfmPerSqFt:F3} CFM/sf)",
                OldValue = $"{currentCfmPerSqFt:F3} CFM/sf", NewValue = $"{cfmPerSqFt:F3} CFM/sf",
                NeedsReview = !isZero, IsApproved = isZero,
                ApplyActionWithResult = () => param.Set(internalTarget)
            });
        }
    }
}
