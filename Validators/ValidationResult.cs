using Autodesk.Revit.DB;

namespace HAPSync.Validators;

/// <summary>
/// Represents the result of a validation check.
/// </summary>
public class ValidationResult
{
    public string ValidatorName { get; set; } = string.Empty;
    public ValidationStatus Status { get; set; } = ValidationStatus.Passed;
    public List<ValidationIssue> Issues { get; set; } = [];

    /// <summary>
    /// Creates a new ValidationResult with the specified validator name.
    /// </summary>
    public static ValidationResult Create(string validatorName) => new()
    {
        ValidatorName = validatorName,
        Issues = []
    };

    /// <summary>
    /// Updates the status based on the current issues.
    /// </summary>
    public void UpdateStatus()
    {
        if (Issues.Any(i => i.Severity == IssueSeverity.Error))
            Status = ValidationStatus.Failed;
        else if (Issues.Any(i => i.Severity == IssueSeverity.Warning))
            Status = ValidationStatus.Warning;
        else
            Status = ValidationStatus.Passed;
    }
}

/// <summary>
/// Represents a single validation issue found during model checking.
/// </summary>
public class ValidationIssue
{
    public ElementId ElementId { get; set; } = ElementId.InvalidElementId;
    public string Message { get; set; } = string.Empty;
    public IssueSeverity Severity { get; set; } = IssueSeverity.Info;
    public string Category { get; set; } = string.Empty;
}

/// <summary>
/// Overall status of a validation check.
/// </summary>
public enum ValidationStatus { Passed, Warning, Failed }

/// <summary>
/// Severity level of a validation issue.
/// </summary>
public enum IssueSeverity { Info, Warning, Error }