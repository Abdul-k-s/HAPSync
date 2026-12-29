using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace HAPSync.Models;

public class ProposedAction : INotifyPropertyChanged
{
    private bool _isApproved = true;

    public string Description { get; set; } = string.Empty;
    public string ElementName { get; set; } = string.Empty;
    public string OldValue { get; set; } = string.Empty;
    public string NewValue { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public bool NeedsReview { get; set; } = false;

    /// <summary>
    /// Optional Revit ElementId value (long) for double-click zoom/select in ReviewActionsDialog.
    /// Null for XML-only or summary actions.
    /// </summary>
    public long? RevitElementId { get; set; }

    public string ElementIdDisplay => RevitElementId.HasValue ? RevitElementId.Value.ToString() : "-";
    
    public bool IsApproved
    {
        get => _isApproved;
        set
        {
            if (_isApproved != value)
            {
                _isApproved = value;
                OnPropertyChanged();
            }
        }
    }

    public Action? ApplyAction { get; set; }
    public Func<bool>? ApplyActionWithResult { get; set; }

    public bool HasExecutableAction => ApplyAction != null || ApplyActionWithResult != null;

    public bool Execute()
    {
        if (ApplyActionWithResult != null)
            return ApplyActionWithResult.Invoke();

        if (ApplyAction != null)
        {
            ApplyAction.Invoke();
            return true;
        }

        return false;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

