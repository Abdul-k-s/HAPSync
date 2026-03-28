using System.Reflection;
using Autodesk.Revit.UI;
using TaskDialog = Autodesk.Revit.UI.TaskDialog;

namespace HAPSync;

/// <summary>
/// Main application entry point for the HAPSync Revit add-in.
/// Creates the ribbon UI for HAP integration tools.
/// </summary>
public class App : IExternalApplication
{
    public const string TabName = "HAP Sync";
    public const string PreProcessorPanelName = "Pre-Processor";
    public const string ExportPanelName = "Export";

    public Result OnStartup(UIControlledApplication application)
    {
        try
        {
            CreateRibbonTab(application);
            return Result.Succeeded;
        }
        catch (Exception ex)
        {
            TaskDialog.Show("HAPSync Error", 
                $"Failed to initialize HAPSync add-in:\n{ex.Message}");
            return Result.Failed;
        }
    }

    public Result OnShutdown(UIControlledApplication application)
    {
        return Result.Succeeded;
    }

    private void CreateRibbonTab(UIControlledApplication application)
    {
        string assemblyPath = Assembly.GetExecutingAssembly().Location;

        // Create the custom ribbon tab
        try
        {
            application.CreateRibbonTab(TabName);
        }
        catch (Autodesk.Revit.Exceptions.ArgumentException)
        {
            // Tab already exists - this is fine
        }

        // Create or get the Pre-Processor panel
        RibbonPanel? preProcessorPanel = GetOrCreatePanel(application, PreProcessorPanelName);
        if (preProcessorPanel != null)
        {
            AddValidateModelButton(preProcessorPanel, assemblyPath);
        }

        // Create or get the Export panel
        RibbonPanel? exportPanel = GetOrCreatePanel(application, ExportPanelName);
        if (exportPanel != null)
        {
            AddExportGbXmlButton(exportPanel, assemblyPath);
        }
    }

    private static RibbonPanel? GetOrCreatePanel(UIControlledApplication application, string panelName)
    {
        // Check if panel already exists
        var existingPanels = application.GetRibbonPanels(TabName);
        var panel = existingPanels.FirstOrDefault(p => p.Name == panelName);
        
        if (panel != null)
            return panel;

        try
        {
            return application.CreateRibbonPanel(TabName, panelName);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void AddValidateModelButton(RibbonPanel panel, string assemblyPath)
    {
        var buttonData = new PushButtonData(
            name: "ValidateModel",
            text: "Validate\nModel",
            assemblyName: assemblyPath,
            className: "HAPSync.Commands.HAPPreProcessorCommand")
        {
            ToolTip = "Validate the current model for HAP export compatibility",
            LongDescription = "Runs a series of validation checks on the current Revit model " +
                              "to ensure it is ready for gbXML export to Carrier HAP.\n\n" +
                              "Checks include:\n" +
                              "• Space boundaries and volumes\n" +
                              "• Zone assignments\n" +
                              "• Plenum identification\n" +
                              "• Building envelope thermal properties\n" +
                              "• Construction/material assignments\n\n" +
                              "After validation, you can export a detailed HTML report."
        };

        panel.AddItem(buttonData);
    }

    private static void AddExportGbXmlButton(RibbonPanel panel, string assemblyPath)
    {
        var buttonData = new PushButtonData(
            name: "ExportGbXml",
            text: "Export\ngbXML",
            assemblyName: assemblyPath,
            className: "HAPSync.Commands.ExportGbXmlCommand")
        {
            ToolTip = "Export the model to gbXML with HAP-specific optimizations",
            LongDescription = "Exports the current Revit model to gbXML format with " +
                              "automatic fixes and optimizations for Carrier HAP import.\n\n" +
                              "Optimizations include:\n" +
                              "• Fix invalid space/zone references\n" +
                              "• Map Revit space types to HAP equivalents\n" +
                              "• Clean up construction references\n" +
                              "• Remove invalid CAD object IDs\n\n" +
                              "The exported file can be directly imported into HAP v6.2 or later."
        };

        panel.AddItem(buttonData);
    }
}
