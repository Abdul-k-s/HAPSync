using System.Diagnostics;
using System.Reflection;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using HAPSync.Utils;
using TaskDialog = Autodesk.Revit.UI.TaskDialog;
using TaskDialogResult = Autodesk.Revit.UI.TaskDialogResult;

namespace HAPSync.Commands;

[Transaction(TransactionMode.ReadOnly)]
[Regeneration(RegenerationOption.Manual)]
public class AboutCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
        string appDataDir = HAPSyncLogger.GetAppDataDirectory();

        var dialog = new TaskDialog("About HAPSync")
        {
            MainInstruction = $"HAPSync v{version} — Revit to Carrier HAP Integration",
            MainContent = "Bidirectional pre-processor, gbXML optimizer, ASHRAE defaults tool, and HAP load importer.\n\n" +
                          $"Configuration & Log Directory:\n{appDataDir}\n\n" +
                          "Config files:\n" +
                          "• space-validation-config.json\n" +
                          "• export-mapping-config.json\n" +
                          "• load-import-config.json\n" +
                          "• ashrae-defaults.json\n" +
                          "• hapsync.log",
            TitleAutoPrefix = false
        };

        dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Open Config & Log Folder", "Inspect or edit JSON config files and hapsync.log in Explorer");
        dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Close");

        if (dialog.Show() == TaskDialogResult.CommandLink1)
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{appDataDir}\"",
                UseShellExecute = true
            });
        }

        return Result.Succeeded;
    }
}
