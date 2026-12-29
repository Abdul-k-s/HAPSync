using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using HAPSync.Reports;
using HAPSync.Validators;
using Color = System.Windows.Media.Color;
using MessageBox = System.Windows.MessageBox;
using ValidationResult = HAPSync.Validators.ValidationResult;

namespace HAPSync.Dialogs;

/// <summary>
/// View model for displaying validation issues in the grid.
/// </summary>
public class ValidationIssueViewModel
{
    public string ValidatorName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public IssueSeverity Severity { get; set; }
    public ElementId ElementId { get; set; } = ElementId.InvalidElementId;
    
    public string ElementIdDisplay => ElementId != ElementId.InvalidElementId 
        ? ElementId.Value.ToString() 
        : "-";
}

/// <summary>
/// Dialog for displaying validation results in a grid format.
/// </summary>
public partial class ValidationResultsDialog : Window
{
    private readonly Document _document;
    private readonly List<ValidationResult> _results;
    private readonly ObservableCollection<ValidationIssueViewModel> _allIssues = [];
    private readonly ICollectionView _issuesView;

    public ValidationResultsDialog(Document document, List<ValidationResult> results)
    {
        InitializeComponent();
        
        _document = document;
        _results = results;
        
        // Build flat list of all issues
        foreach (var result in results)
        {
            foreach (var issue in result.Issues)
            {
                _allIssues.Add(new ValidationIssueViewModel
                {
                    ValidatorName = result.ValidatorName,
                    Category = issue.Category,
                    Message = issue.Message,
                    Severity = issue.Severity,
                    ElementId = issue.ElementId
                });
            }
        }
        
        // Set up the collection view for filtering
        _issuesView = CollectionViewSource.GetDefaultView(_allIssues);
        _issuesView.Filter = FilterIssues;
        IssuesGrid.ItemsSource = _issuesView;
        
        // Populate filter dropdowns
        PopulateFilters();
        
        // Set up status header
        UpdateStatusHeader();
        
        // Handle selection changes
        IssuesGrid.SelectionChanged += IssuesGrid_SelectionChanged;
    }

    private void PopulateFilters()
    {
        ValidatorFilter.Items.Clear();
        ValidatorFilter.Items.Add(new ComboBoxItem { Content = "All", IsSelected = true });
        
        foreach (var validatorName in _results.Select(r => r.ValidatorName).Distinct())
        {
            ValidatorFilter.Items.Add(new ComboBoxItem { Content = validatorName });
        }
    }

    private void UpdateStatusHeader()
    {
        int errorCount = _allIssues.Count(i => i.Severity == IssueSeverity.Error);
        int warningCount = _allIssues.Count(i => i.Severity == IssueSeverity.Warning);
        int infoCount = _allIssues.Count(i => i.Severity == IssueSeverity.Info);
        
        if (errorCount > 0)
        {
            StatusText.Text = "Model validation completed with errors";
            StatusBorder.Background = new SolidColorBrush(Color.FromRgb(211, 47, 47)); // Red
        }
        else if (warningCount > 0)
        {
            StatusText.Text = "Model validation completed with warnings";
            StatusBorder.Background = new SolidColorBrush(Color.FromRgb(245, 124, 0)); // Orange
        }
        else
        {
            StatusText.Text = "Model validation passed";
            StatusBorder.Background = new SolidColorBrush(Color.FromRgb(56, 142, 60)); // Green
        }
        
        SummaryText.Text = $"Total: {_allIssues.Count} issues ({errorCount} errors, {warningCount} warnings, {infoCount} info)";
    }

    private bool FilterIssues(object item)
    {
        if (item is not ValidationIssueViewModel issue)
            return false;
        
        // Validator filter
        var validatorItem = ValidatorFilter.SelectedItem as ComboBoxItem;
        string validatorFilter = validatorItem?.Content?.ToString() ?? "All";
        if (validatorFilter != "All" && issue.ValidatorName != validatorFilter)
            return false;
        
        // Severity filter
        var severityItem = SeverityFilter.SelectedItem as ComboBoxItem;
        string severityFilter = severityItem?.Content?.ToString() ?? "All";
        if (severityFilter != "All" && issue.Severity.ToString() != severityFilter)
            return false;
        
        return true;
    }

    private void ValidatorFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _issuesView?.Refresh();
    }

    private void SeverityFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _issuesView?.Refresh();
    }

    private void IssuesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selected = IssuesGrid.SelectedItem as ValidationIssueViewModel;
        
        // Don't enable for types or materials, just simple elements
        bool isValidElement = false;
        if (selected != null && selected.ElementId != ElementId.InvalidElementId)
        {
            var elem = _document.GetElement(selected.ElementId);
            if (elem != null && !(elem is ElementType) && !(elem is Material))
            {
                isValidElement = true;
            }
        }
        
        SelectElementButton.IsEnabled = isValidElement;
    }

    private void IssuesGrid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        SelectElement_Click(sender, e);
    }

    private void SelectElement_Click(object sender, RoutedEventArgs e)
    {
        if (IssuesGrid.SelectedItem is ValidationIssueViewModel issue && 
            issue.ElementId != ElementId.InvalidElementId)
        {
            try
            {
                var uiDoc = new UIDocument(_document);
                uiDoc.Selection.SetElementIds([issue.ElementId]);
                uiDoc.ShowElements(issue.ElementId);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not select element: {ex.Message}", 
                    "Selection Error", 
                    MessageBoxButton.OK, 
                    MessageBoxImage.Warning);
            }
        }
    }

    private void ExportReport_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string reportPath = HtmlReportGenerator.SaveReport(_document, _results);
            
            Process.Start(new ProcessStartInfo
            {
                FileName = reportPath,
                UseShellExecute = true
            });

            MessageBox.Show($"Report saved to:\n{reportPath}", 
                "HAPSync", 
                MessageBoxButton.OK, 
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to generate report:\n{ex.Message}", 
                "HAPSync Error", 
                MessageBoxButton.OK, 
                MessageBoxImage.Error);
        }
    }

    private void ConfigureValidation_Click(object sender, RoutedEventArgs e)
    {
        var settingsDialog = new SpaceValidationSettingsDialog();
        settingsDialog.ShowDialog();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
