using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using HAPSync.Dialogs;
using HAPSync.Validators;
using TaskDialog = Autodesk.Revit.UI.TaskDialog;

namespace HAPSync.Commands;

/// <summary>
/// Pre-processor command that orchestrates model validation checks
/// before gbXML export to Carrier HAP.
/// </summary>
[Transaction(TransactionMode.ReadOnly)]
[Regeneration(RegenerationOption.Manual)]
public class HAPPreProcessorCommand : IExternalCommand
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
            TaskDialog.Show("HAPSync", "Please open a document before running validation.");
            return Result.Cancelled;
        }

        Document doc = uiDoc.Document;

        try
        {
            // Collect all validators
            var validators = GetValidators();

            // Run all validations and collect results
            var results = new List<ValidationResult>();
            foreach (var validator in validators)
            {
                var result = validator.Validate(doc);
                results.Add(result);
            }

            // Show summary dialog with option to export report
            ShowValidationSummary(doc, results);

            return Result.Succeeded;
        }
        catch (Exception ex)
        {
            message = ex.Message;
            TaskDialog.Show("HAPSync Error", $"Validation failed:\n{ex.Message}");
            return Result.Failed;
        }
    }

    /// <summary>
    /// Returns all available model validators.
    /// </summary>
    private static List<IModelValidator> GetValidators()
    {
        return
        [
            new LocationWeatherValidator(),
            new SpaceValidator(),
            new ZoneValidator(),
            new PlenumValidator(),
            new BuildingEnvelopeValidator(),
            new ConstructionValidator()
        ];
    }

    /// <summary>
    /// Displays a summary dialog of all validation results.
    /// </summary>
    private static void ShowValidationSummary(Document doc, List<ValidationResult> results)
    {
        var dialog = new ValidationResultsDialog(doc, results);
        dialog.ShowDialog();
    }
}
