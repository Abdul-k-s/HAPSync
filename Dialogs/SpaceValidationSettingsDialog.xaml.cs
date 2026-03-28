using System.Collections.ObjectModel;
using System.Windows;
using HAPSync.Config;

namespace HAPSync.Dialogs;

/// <summary>
/// Dialog for configuring space validation parameters.
/// </summary>
public partial class SpaceValidationSettingsDialog : Window
{
    private ObservableCollection<SpaceParameterCheck> _parameters = [];

    public SpaceValidationSettingsDialog()
    {
        InitializeComponent();
        LoadConfiguration();
    }

    private void LoadConfiguration()
    {
        var config = SpaceValidationConfigManager.Load();
        _parameters = new ObservableCollection<SpaceParameterCheck>(config.Parameters);
        ParameterGrid.ItemsSource = _parameters;
    }

    private void AddParameter_Click(object sender, RoutedEventArgs e)
    {
        var newParam = new SpaceParameterCheck
        {
            ParameterName = "New Parameter",
            Description = "Enter description",
            IsEnabled = true
        };
        _parameters.Add(newParam);
        ParameterGrid.SelectedItem = newParam;
        ParameterGrid.ScrollIntoView(newParam);
    }

    private void RemoveParameter_Click(object sender, RoutedEventArgs e)
    {
        if (ParameterGrid.SelectedItem is SpaceParameterCheck selected)
        {
            _parameters.Remove(selected);
        }
    }

    private void ResetDefaults_Click(object sender, RoutedEventArgs e)
    {
        var result = System.Windows.MessageBox.Show(
            "Reset all parameters to defaults? This will discard any custom parameters.",
            "Confirm Reset",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Question);

        if (result == System.Windows.MessageBoxResult.Yes)
        {
            var defaultConfig = SpaceValidationConfig.CreateDefault();
            _parameters.Clear();
            foreach (var param in defaultConfig.Parameters)
            {
                _parameters.Add(param);
            }
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var config = new SpaceValidationConfig
        {
            Parameters = [.. _parameters]
        };
        SpaceValidationConfigManager.Save(config);
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
