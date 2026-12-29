using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using HAPSync.Models;
using HAPSync.Dialogs;
using HAPSync.Import;
using HAPSync.Config;
using HAPSync.Reports;
using HAPSync.Utils;
using TaskDialog = Autodesk.Revit.UI.TaskDialog;
using TaskDialogResult = Autodesk.Revit.UI.TaskDialogResult;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;

namespace HAPSync.Commands;

[Transaction(TransactionMode.Manual)]
public class HAPLoadImporterCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var uidoc = commandData.Application.ActiveUIDocument;
        if (uidoc == null) { TaskDialog.Show("HAPSync", "Please open a document first."); return Result.Cancelled; }
        var doc = uidoc.Document;

        var dlg = new OpenFileDialog { Filter = "HAP Export Files (*.csv;*.tsv;*.txt)|*.csv;*.tsv;*.txt|All Files (*.*)|*.*", Title = "Select HAP Load Export File" };
        if (dlg.ShowDialog() != true) return Result.Cancelled;

        LoadParseResult parseResult;
        try { parseResult = LoadFileParser.Parse(dlg.FileName); }
        catch (Exception ex)
        {
            HAPSyncLogger.LogError(nameof(HAPLoadImporterCommand), $"Failed to parse '{dlg.FileName}'.", ex);
            TaskDialog.Show("Error", $"Failed to parse file:\n{ex.Message}");
            return Result.Failed;
        }

        if (parseResult.RowErrors.Any())
            HAPSyncLogger.LogWarning(nameof(HAPLoadImporterCommand), $"Parse warnings: {string.Join(" | ", parseResult.RowErrors.Take(10))}");

        if (!parseResult.Records.Any())
        {
            string errDetail = parseResult.RowErrors.Any() ? "\n\nParse errors:\n" + string.Join("\n", parseResult.RowErrors.Take(10)) : "";
            TaskDialog.Show("Error", $"No valid space load rows found.{errDetail}");
            return Result.Failed;
        }

        var spaces = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_MEPSpaces).WhereElementIsNotElementType().ToElements().ToList();
        var actions = new List<ProposedAction>();
        var cfg = LoadImportConfigManager.Load(doc);
        var coolingUnit = parseResult.DetectedCoolingUnit ?? cfg.CoolingLoadUnit;
        var heatingUnit = parseResult.DetectedHeatingUnit ?? cfg.HeatingLoadUnit;
        var airflowUnit = parseResult.DetectedAirflowUnit ?? cfg.AirflowUnit;

        var matchedSpaceIds = new HashSet<long>();
        int unmatchedCsvCount = 0;

        foreach (var d in parseResult.Records)
        {
            Element? match = null;
            bool isAmbiguous = false;

            if (!string.IsNullOrWhiteSpace(d.GbXmlId))
            {
                string digits = Regex.Match(d.GbXmlId, @"\d+").Value;
                if (long.TryParse(digits, out long id)) match = spaces.FirstOrDefault(s => s.Id.Value == id);
            }
            if (match == null && !string.IsNullOrWhiteSpace(d.SpaceNumber))
            {
                var numMatches = spaces.Where(s => string.Equals(s.get_Parameter(BuiltInParameter.ROOM_NUMBER)?.AsString()?.Trim(), d.SpaceNumber.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
                if (numMatches.Count == 1) match = numMatches[0];
                else if (numMatches.Count > 1) isAmbiguous = true;
            }
            if (match == null && !isAmbiguous && !string.IsNullOrWhiteSpace(d.SpaceName))
            {
                var nameMatches = spaces.Where(s => string.Equals(s.get_Parameter(BuiltInParameter.ROOM_NAME)?.AsString()?.Trim(), d.SpaceName.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
                if (nameMatches.Count == 1) match = nameMatches[0];
                else if (nameMatches.Count > 1) isAmbiguous = true;
            }

            if (isAmbiguous)
            {
                actions.Add(new ProposedAction { Category = "Space Matching", ElementName = $"{d.SpaceNumber} - {d.SpaceName}".Trim(' ', '-'), Description = "Ambiguous match: multiple Revit spaces share this name/number.", OldValue = "Multiple", NewValue = "<needs review>", NeedsReview = true, IsApproved = false });
                continue;
            }
            if (match == null) { unmatchedCsvCount++; continue; }

            matchedSpaceIds.Add(match.Id.Value);
            var name = $"{match.get_Parameter(BuiltInParameter.ROOM_NUMBER)?.AsString()} - {match.get_Parameter(BuiltInParameter.ROOM_NAME)?.AsString()}";
            CreateAction(match, cfg.CoolingLoadParameter, BuiltInParameter.ROOM_DESIGN_COOLING_LOAD_PARAM, d.CoolingLoad, coolingUnit, name, "Cooling Load", actions);
            CreateAction(match, cfg.HeatingLoadParameter, BuiltInParameter.ROOM_DESIGN_HEATING_LOAD_PARAM, d.HeatingLoad, heatingUnit, name, "Heating Load", actions);
            CreateAction(match, cfg.AirflowParameter, BuiltInParameter.ROOM_DESIGN_SUPPLY_AIRFLOW_PARAM, d.Airflow, airflowUnit, name, "Supply Airflow", actions);
        }

        if (unmatchedCsvCount > 0)
            actions.Add(new ProposedAction { Category = "Unmatched CSV Rows", ElementName = $"{unmatchedCsvCount} Row(s)", Description = $"{unmatchedCsvCount} CSV row(s) did not match any Revit space.", OldValue = "-", NewValue = "<needs review>", NeedsReview = true, IsApproved = false });

        int unmatchedRevitCount = spaces.Count - matchedSpaceIds.Count;
        if (unmatchedRevitCount > 0)
            actions.Add(new ProposedAction { Category = "Unmatched Revit Spaces", ElementName = $"{unmatchedRevitCount} Space(s)", Description = $"{unmatchedRevitCount} Revit space(s) had no matching CSV row.", OldValue = "-", NewValue = "<info>", NeedsReview = false, IsApproved = false });

        if (!actions.Any()) { TaskDialog.Show("Result", "No matching spaces or differences found."); return Result.Succeeded; }

        var wnd = new ReviewActionsDialog(actions, doc);
        if (wnd.ShowDialog() != true) return Result.Cancelled;

        var toApply = actions.Where(a => a.IsApproved && a.HasExecutableAction).ToList();
        int successCount = 0, failCount = 0;
        if (toApply.Any())
        {
            using var t = new Transaction(doc, "Import HAP Loads");
            t.Start();
            foreach (var a in toApply)
            {
                try
                {
                    if (a.Execute()) successCount++;
                    else { failCount++; HAPSyncLogger.LogWarning(nameof(HAPLoadImporterCommand), $"Set returned false for {a.ElementName} ({a.Category})."); }
                }
                catch (Exception ex) { failCount++; HAPSyncLogger.LogError(nameof(HAPLoadImporterCommand), $"Failed {a.Category} on {a.ElementName}.", ex); }
            }
            t.Commit();
        }
        ShowSummaryDialog(doc, actions, successCount, failCount, parseResult.RowErrors.Count);
        return Result.Succeeded;
    }

    private static Parameter? ResolveWritableParameter(Element s, string target, BuiltInParameter fallback, out bool wasReadOnly)
    {
        wasReadOnly = false;
        var p = s.LookupParameter(target);
        if (p != null && !p.IsReadOnly) return p;
        if (p != null && p.IsReadOnly) wasReadOnly = true;

        var fb = s.get_Parameter(fallback);
        if (fb != null && !fb.IsReadOnly) { wasReadOnly = false; return fb; }
        if (fb != null && fb.IsReadOnly) wasReadOnly = true;
        return null;
    }

    private static void CreateAction(Element s, string target, BuiltInParameter def, double val, LoadUnit loadUnit, string name, string cat, List<ProposedAction> actions)
    {
        if (val <= 0) return;
        var p = ResolveWritableParameter(s, target, def, out bool wasReadOnly);
        if (p == null)
        {
            if (wasReadOnly)
                actions.Add(new ProposedAction { Category = cat, ElementName = name, RevitElementId = s.Id.Value, Description = $"Parameter '{target}' is read-only. Update LoadImportConfig.", OldValue = "Read-Only", NewValue = $"{val:F2} {loadUnit}", NeedsReview = true, IsApproved = false });
            return;
        }

        double internalVal = UnitConverter.ConvertToInternalLoad(val, loadUnit);
        double oldVal = UnitConverter.ConvertFromInternalLoad(p.AsDouble(), loadUnit);
        double relativeDiff = UnitConverter.ComputeRelativeDifference(oldVal, val);

        if (UnitConverter.IsSignificantChange(oldVal, val))
        {
            actions.Add(new ProposedAction
            {
                Category = cat, ElementName = name, RevitElementId = s.Id.Value,
                Description = $"Update {p.Definition.Name} ({loadUnit})",
                OldValue = $"{oldVal:F2} {loadUnit}", NewValue = $"{val:F2} {loadUnit}",
                NeedsReview = relativeDiff > 0.5,
                ApplyActionWithResult = () => p.Set(internalVal)
            });
        }
    }

    private static void CreateAction(Element s, string target, BuiltInParameter def, double val, AirflowUnit airflowUnit, string name, string cat, List<ProposedAction> actions)
    {
        if (val <= 0) return;
        var p = ResolveWritableParameter(s, target, def, out bool wasReadOnly);
        if (p == null)
        {
            if (wasReadOnly)
                actions.Add(new ProposedAction { Category = cat, ElementName = name, RevitElementId = s.Id.Value, Description = $"Parameter '{target}' is read-only. Update LoadImportConfig.", OldValue = "Read-Only", NewValue = $"{val:F2} {airflowUnit}", NeedsReview = true, IsApproved = false });
            return;
        }

        double internalVal = UnitConverter.ConvertToInternalAirflow(val, airflowUnit);
        double oldVal = UnitConverter.ConvertFromInternalAirflow(p.AsDouble(), airflowUnit);
        double relativeDiff = UnitConverter.ComputeRelativeDifference(oldVal, val);

        if (UnitConverter.IsSignificantChange(oldVal, val))
        {
            actions.Add(new ProposedAction
            {
                Category = cat, ElementName = name, RevitElementId = s.Id.Value,
                Description = $"Update {p.Definition.Name} ({airflowUnit})",
                OldValue = $"{oldVal:F2} {airflowUnit}", NewValue = $"{val:F2} {airflowUnit}",
                NeedsReview = relativeDiff > 0.5,
                ApplyActionWithResult = () => p.Set(internalVal)
            });
        }
    }

    private static void ShowSummaryDialog(Document doc, List<ProposedAction> actions, int successCount, int failCount, int parseErrors)
    {
        var summary = new TaskDialog("HAP Load Import Complete")
        {
            MainInstruction = $"Applied {successCount} load update(s) (Failed: {failCount})",
            MainContent = parseErrors > 0
                ? $"Note: {parseErrors} row parse warning(s) logged to:\n{HAPSyncLogger.GetLogFilePath()}"
                : $"Log file: {HAPSyncLogger.GetLogFilePath()}",
            TitleAutoPrefix = false
        };
        summary.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "View Actions Report", "Save and open an HTML audit report of all changes");
        summary.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Close");

        if (summary.Show() == TaskDialogResult.CommandLink1)
        {
            string reportPath = HtmlReportGenerator.SaveActionsReport(doc, actions, "HAP Load Import Report");
            Process.Start(new ProcessStartInfo { FileName = reportPath, UseShellExecute = true });
        }
    }
}
