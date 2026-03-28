using Autodesk.Revit.DB;

namespace HAPSync.Validators;

/// <summary>
/// Interface for model validators that check specific aspects of the Revit model
/// for HAP export compatibility.
/// </summary>
public interface IModelValidator
{
    /// <summary>
    /// Gets the display name of this validator.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets a description of what this validator checks.
    /// </summary>
    string Description { get; }

    /// <summary>
    /// Validates the specified document and returns the results.
    /// </summary>
    /// <param name="doc">The Revit document to validate.</param>
    /// <returns>A ValidationResult containing any issues found.</returns>
    ValidationResult Validate(Document doc);
}