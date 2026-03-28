using System.Diagnostics;
using System.IO;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using HAPSync.Export;
using Microsoft.Win32;
using TaskDialog = Autodesk.Revit.UI.TaskDialog;
using TaskDialogResult = Autodesk.Revit.UI.TaskDialogResult;

namespace HAPSync.Commands;

/// <summary>
/// Command to export the Revit model to gbXML with HAP-specific optimizations.
/// </summary>
[Transaction(TransactionMode.ReadOnly)]
[Regeneration(RegenerationOption.Manual)]
public class ExportGbXmlCommand : IExternalCommand
{
    public Result Execute(
        ExternalCommandData commandData,
        ref string message,
        ElementSet elements)
    {
        UIApplication uiApp = commandData.Application;
        UIDocument uiDoc = uiApp.ActiveUIDocument;

        if (uiDoc == null)
        {
            TaskDialog.Show("HAPSync", "Please open a document before exporting.");
            return Result.Cancelled;
        }

        Document doc = uiDoc.Document;

        try
        {
            // Show save file dialog
            string? outputPath = GetSaveFilePath(doc);
            if (string.IsNullOrEmpty(outputPath))
                return Result.Cancelled;

            // Show options dialog
            var options = ShowOptionsDialog();
            if (options == null)
                return Result.Cancelled;

            // Run export
            var exporter = new GbXmlExporter(doc, options);
            var result = exporter.Export(outputPath);

            if (result.Success)
            {
                ShowSuccessDialog(result);
            }
            else
            {
                ShowErrorDialog(result);
                return Result.Failed;
            }

            return Result.Succeeded;
        }
        catch (Exception ex)
        {
            message = ex.Message;
            TaskDialog.Show("HAPSync Error", $"Export failed:\n{ex.Message}");
            return Result.Failed;
        }
    }

    private static string? GetSaveFilePath(Document doc)
    {
        // Determine default filename
        string defaultName = "Model";
        if (!string.IsNullOrEmpty(doc.Title))
        {
            defaultName = Path.GetFileNameWithoutExtension(doc.Title);
        }

        // Determine default directory
        string defaultDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (!string.IsNullOrEmpty(doc.PathName))
        {
            defaultDir = Path.GetDirectoryName(doc.PathName) ?? defaultDir;
        }

        // Use Windows Forms SaveFileDialog
        using var dialog = new System.Windows.Forms.SaveFileDialog
        {
            Title = "Export gbXML for HAP",
            Filter = "gbXML Files (*.xml)|*.xml|All Files (*.*)|*.*",
            DefaultExt = "xml",
            FileName = $"{defaultName}_HAP.xml",
            InitialDirectory = defaultDir,
            OverwritePrompt = true
        };

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            return dialog.FileName;
        }

        return null;
    }

    private static GbXmlExportOptions? ShowOptionsDialog()
    {
        var dialog = new TaskDialog("gbXML Export Options")
        {
            MainInstruction = "Configure gbXML Export for HAP",
            MainContent = "The export will include HAP-specific optimizations:\n\n" +
                          "• Fix invalid space/zone references\n" +
                          "• Map Revit space types to HAP equivalents\n" +
                          "• Clean up construction references\n" +
                          "• Remove invalid CAD object IDs",
            TitleAutoPrefix = false,
            AllowCancellation = true
        };

        dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink1,
            "Export with Second-Level Boundaries",
            "Recommended for detailed HAP analysis");

        dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink2,
            "Export with Simple Boundaries",
            "Faster export, may have less detail");

        dialog.CommonButtons = TaskDialogCommonButtons.Cancel;

        var result = dialog.Show();

        return result switch
        {
            TaskDialogResult.CommandLink1 => new GbXmlExportOptions
            {
                IncludeSecondLevelBoundaries = true,
                MapSpaceTypes = true
            },
            TaskDialogResult.CommandLink2 => new GbXmlExportOptions
            {
                IncludeSecondLevelBoundaries = false,
                SimplifyGeometry = true,
                MapSpaceTypes = true
            },
            _ => null
        };
    }

    private static void ShowSuccessDialog(ExportResult result)
    {
        var dialog = new TaskDialog("Export Complete")
        {
            MainInstruction = "gbXML Export Successful",
            MainContent = $"File saved to:\n{result.OutputPath}\n\n" +
                          $"Fixes applied: {result.FixesApplied}",
            TitleAutoPrefix = false
        };

        if (result.Warnings.Count > 0)
        {
            dialog.MainContent += $"\n\nWarnings ({result.Warnings.Count}):";
            foreach (var warning in result.Warnings.Take(5))
            {
                dialog.MainContent += $"\n• {warning}";
            }
            if (result.Warnings.Count > 5)
            {
                dialog.MainContent += $"\n• ... and {result.Warnings.Count - 5} more";
            }
        }

        dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink1,
            "Open File Location",
            "Open the folder containing the exported file");

        dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink2,
            "Open in HAP",
            "Launch HAP and import the gbXML file (if HAP is installed)");

        dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink3,
            "Close",
            "Close this dialog");

        var dialogResult = dialog.Show();

        if (dialogResult == TaskDialogResult.CommandLink1)
        {
            // Open file location
            string? folder = Path.GetDirectoryName(result.OutputPath);
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{result.OutputPath}\"",
                    UseShellExecute = true
                });
            }
        }
        else if (dialogResult == TaskDialogResult.CommandLink2)
        {
            // Try to open HAP
            LaunchHap(result.OutputPath);
        }
    }

    private static void ShowErrorDialog(ExportResult result)
    {
        string errorList = string.Join("\n", result.Errors.Select(e => $"• {e}"));
        
        TaskDialog.Show("Export Failed",
            $"The gbXML export encountered errors:\n\n{errorList}");
    }

    private static void LaunchHap(string gbXmlPath)
    {
        // Try to find HAP installation
        string[] possiblePaths =
        [
            @"C:\Program Files\Carrier\HAP\HAP.exe",
            @"C:\Program Files (x86)\Carrier\HAP\HAP.exe",
            @"C:\Program Files\Carrier\Hourly Analysis Program\HAP.exe",
            @"C:\Program Files (x86)\Carrier\Hourly Analysis Program\HAP.exe"
        ];

        string? hapPath = possiblePaths.FirstOrDefault(File.Exists);

        // Also try registry
        if (string.IsNullOrEmpty(hapPath))
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(
                    @"SOFTWARE\Carrier\HAP");
                hapPath = key?.GetValue("InstallPath")?.ToString();
                if (!string.IsNullOrEmpty(hapPath))
                {
                    hapPath = Path.Combine(hapPath, "HAP.exe");
                    if (!File.Exists(hapPath))
                        hapPath = null;
                }
            }
            catch
            {
                // Registry access failed
            }
        }

        if (!string.IsNullOrEmpty(hapPath))
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = hapPath,
                    Arguments = $"\"{gbXmlPath}\"",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HAPSync",
                    $"Found HAP but could not launch it:\n{ex.Message}\n\n" +
                    $"Please open HAP manually and import:\n{gbXmlPath}");
            }
        }
        else
        {
            TaskDialog.Show("HAPSync",
                $"Could not find HAP installation.\n\n" +
                $"Please open HAP manually and import:\n{gbXmlPath}");
        }
    }
}
