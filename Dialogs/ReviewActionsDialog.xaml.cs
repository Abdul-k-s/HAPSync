using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using MessageBox = System.Windows.MessageBox;
using HAPSync.Models;

namespace HAPSync.Dialogs;

public partial class ReviewActionsDialog : Window
{
    private readonly Document? _document;
    public ObservableCollection<ProposedAction> Actions { get; }

    public ReviewActionsDialog(IEnumerable<ProposedAction> actions, Document? document = null)
    {
        InitializeComponent();
        _document = document;
        Actions = new ObservableCollection<ProposedAction>(actions);
        ActionsGrid.ItemsSource = Actions;
        SelectElementButton.Visibility = _document != null ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    }

    private void ActionsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selected = ActionsGrid.SelectedItem as ProposedAction;
        SelectElementButton.IsEnabled = _document != null && selected?.RevitElementId != null;
    }

    private void ActionsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        SelectElement_Click(sender, e);
    }

    private void SelectElement_Click(object sender, RoutedEventArgs e)
    {
        if (_document == null) return;
        if (ActionsGrid.SelectedItem is ProposedAction action && action.RevitElementId.HasValue)
        {
            try
            {
                var elemId = new ElementId(action.RevitElementId.Value);
                var uiDoc = new UIDocument(_document);
                uiDoc.Selection.SetElementIds([elemId]);
                uiDoc.ShowElements(elemId);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not select element {action.RevitElementId.Value}: {ex.Message}",
                    "Selection Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

        // Selection helpers above
        private void UnusedPlaceholder() {
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var action in Actions.Where(a => a.HasExecutableAction)) action.IsApproved = true;
    }

    private void DeselectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var action in Actions) action.IsApproved = false;
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}

