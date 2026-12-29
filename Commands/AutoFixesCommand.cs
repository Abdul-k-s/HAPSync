using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.UI;
using HAPSync.Dialogs;
using HAPSync.Models;
using HAPSync.Reports;
using HAPSync.Utils;
using TaskDialog = Autodesk.Revit.UI.TaskDialog;
using TaskDialogResult = Autodesk.Revit.UI.TaskDialogResult;

namespace HAPSync.Commands;

[Transaction(TransactionMode.Manual)]
public class AutoFixesCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var uiDoc = commandData.Application.ActiveUIDocument;
        if (uiDoc == null) { TaskDialog.Show("HAPSync", "Please open a document first."); return Result.Cancelled; }
        var doc = uiDoc.Document;
        var actions = new List<ProposedAction>();

        var spaces = new FilteredElementCollector(doc)
            .OfClass(typeof(SpatialElement)).WhereElementIsNotElementType().OfType<Space>().ToList();

        foreach (var space in spaces)
        {
            string? rName = space.Room?.Name ?? space.get_Parameter(BuiltInParameter.SPACE_ASSOC_ROOM_NAME)?.AsString();
            string? rNum = space.Room?.Number ?? space.get_Parameter(BuiltInParameter.SPACE_ASSOC_ROOM_NUMBER)?.AsString();

            // Revit sets SPACE_ASSOC_ROOM_NAME to "Unoccupied" when a space is not associated with any architectural room.
            if (string.IsNullOrWhiteSpace(rName) || string.Equals(rName, "Unoccupied", StringComparison.OrdinalIgnoreCase))
                continue;

            var sNameParam = space.get_Parameter(BuiltInParameter.ROOM_NAME);
            var sNumParam = space.get_Parameter(BuiltInParameter.ROOM_NUMBER);
            string spaceLabel = $"{space.Number} - {space.Name}";

            if (sNameParam != null && !sNameParam.IsReadOnly && sNameParam.AsString() != rName)
            {
                actions.Add(new ProposedAction
                {
                    Category = "Space Naming", ElementName = spaceLabel, RevitElementId = space.Id.Value,
                    Description = "Sync Name with Architectural Room", OldValue = sNameParam.AsString() ?? "", NewValue = rName,
                    ApplyActionWithResult = () => sNameParam.Set(rName)
                });
            }
            if (!string.IsNullOrWhiteSpace(rNum) && sNumParam != null && !sNumParam.IsReadOnly && sNumParam.AsString() != rNum)
            {
                actions.Add(new ProposedAction
                {
                    Category = "Space Naming", ElementName = spaceLabel, RevitElementId = space.Id.Value,
                    Description = "Sync Number with Architectural Room", OldValue = sNumParam.AsString() ?? "", NewValue = rNum,
                    ApplyActionWithResult = () => sNumParam.Set(rNum)
                });
            }
        }

        // Enable Room Bounding on selected walls, or on all non-room-bounding walls if none are selected
        var selectedWalls = uiDoc.Selection.GetElementIds().Select(id => doc.GetElement(id)).OfType<Wall>().ToList();
        bool checkingAllWalls = selectedWalls.Count == 0;
        var candidateWalls = checkingAllWalls
            ? new FilteredElementCollector(doc).OfClass(typeof(Wall)).OfType<Wall>().ToList()
            : selectedWalls;

        foreach (var wall in candidateWalls)
        {
            var boundingParam = wall.get_Parameter(BuiltInParameter.WALL_ATTR_ROOM_BOUNDING);
            if (boundingParam != null && !boundingParam.IsReadOnly && boundingParam.AsInteger() == 0)
            {
                actions.Add(new ProposedAction
                {
                    Category = "Room Bounding", ElementName = wall.Name ?? $"Wall {wall.Id.Value}", RevitElementId = wall.Id.Value,
                    Description = checkingAllWalls ? "Enable Room Bounding (model wall)" : "Enable Room Bounding (selected wall)",
                    OldValue = "Off", NewValue = "On",
                    NeedsReview = checkingAllWalls, IsApproved = !checkingAllWalls,
                    ApplyActionWithResult = () => boundingParam.Set(1)
                });
            }
        }

        if (!actions.Any()) { TaskDialog.Show("Auto-Fixes", "No issues found to auto-fix."); return Result.Succeeded; }

        var dlg = new ReviewActionsDialog(actions, doc);
        if (dlg.ShowDialog() != true) return Result.Cancelled;

        var toApply = actions.Where(a => a.IsApproved && a.HasExecutableAction).ToList();
        if (!toApply.Any()) return Result.Succeeded;

        int successCount = 0, failCount = 0;
        using (var t = new Transaction(doc, "Mechanical Auto-Fixes"))
        {
            t.Start();
            foreach (var a in toApply)
            {
                try
                {
                    if (a.Execute()) successCount++;
                    else { failCount++; HAPSyncLogger.LogWarning(nameof(AutoFixesCommand), $"Auto-fix failed for {a.ElementName}."); }
                }
                catch (Exception ex) { failCount++; HAPSyncLogger.LogError(nameof(AutoFixesCommand), $"Auto-fix threw for {a.ElementName}.", ex); }
            }
            t.Commit();
        }

        var summary = new TaskDialog("Auto-Fixes Complete") { MainInstruction = $"Applied {successCount} fix(es) (Failed: {failCount})", TitleAutoPrefix = false };
        summary.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "View Actions Report", "Save and open an HTML audit report");
        summary.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Close");
        if (summary.Show() == TaskDialogResult.CommandLink1)
        {
            string reportPath = HtmlReportGenerator.SaveActionsReport(doc, actions, "Auto-Fixes Report");
            Process.Start(new ProcessStartInfo { FileName = reportPath, UseShellExecute = true });
        }
        return Result.Succeeded;
    }
}
