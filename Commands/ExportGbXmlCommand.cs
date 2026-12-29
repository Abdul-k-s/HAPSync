using System.Diagnostics;
using System.IO;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using HAPSync.Export;
using HAPSync.Reports;
using Microsoft.Win32;
using TaskDialog = Autodesk.Revit.UI.TaskDialog;
using TaskDialogResult = Autodesk.Revit.UI.TaskDialogResult;

namespace HAPSync.Commands;

/// <summary>
/// Command to export the Revit model to gbXML with HAP-specific optimizations.
/// </summary>
[Transaction(TransactionMode.Manual)]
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
            var result = exporter.Export(outputPath, actions => { var dialog = new HAPSync.Dialogs.ReviewActionsDialog(actions); return dialog.ShowDialog() == true; });

            if (result.Success)
            {
                ShowSuccessDialog(doc, result);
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
                RemoveMicroSlivers = true,
                MapSpaceTypes = true
            },
            TaskDialogResult.CommandLink2 => new GbXmlExportOptions
            {
                IncludeSecondLevelBoundaries = false,
                RemoveMicroSlivers = true,
                MapSpaceTypes = true
            },
            _ => null
        };
    }

    private static void ShowSuccessDialog(Document doc, ExportResult result)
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

        dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink3, "View Actions Report", "Open the HTML report detailing the fixes applied"); dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink4, "Close", "Close this dialog");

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
            LaunchHap(result.OutputPath);
        }
        else if (dialogResult == TaskDialogResult.CommandLink3)
        {
            string reportPath = HtmlReportGenerator.SaveActionsReport(doc, result.ProposedActions, "gbXML Export Fixes");
            Process.Start(new ProcessStartInfo { FileName = reportPath, UseShellExecute = true });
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
        TaskDialog.Show("HAP Import Instructions",
            "To import this file into Carrier HAP:\n\n" +
            "1. Open Carrier HAP\n" +
            "2. Create or open a project\n" +
            "3. Go to Project -> Import gbXML\n" +
            $"4. Select the file:\n{gbXmlPath}");
    }
}

