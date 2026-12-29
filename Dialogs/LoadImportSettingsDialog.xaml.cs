using System;
using System.Windows;
using Autodesk.Revit.DB;
using HAPSync.Config;
using HAPSync.Utils;

namespace HAPSync.Dialogs;

public partial class LoadImportSettingsDialog : Window
{
    private readonly Document? _doc;

    public LoadImportSettingsDialog(Document? doc = null)
    {
        InitializeComponent();
        _doc = doc;

        CoolingUnitBox.ItemsSource = Enum.GetValues(typeof(LoadUnit));
        HeatingUnitBox.ItemsSource = Enum.GetValues(typeof(LoadUnit));
        AirflowUnitBox.ItemsSource = Enum.GetValues(typeof(AirflowUnit));

        PopulateFields(LoadImportConfigManager.Load(_doc));
    }

    private void PopulateFields(LoadImportConfig cfg)
    {
        CoolingParamBox.Text = cfg.CoolingLoadParameter;
        HeatingParamBox.Text = cfg.HeatingLoadParameter;
        AirflowParamBox.Text = cfg.AirflowParameter;
        CoolingUnitBox.SelectedItem = cfg.CoolingLoadUnit;
        HeatingUnitBox.SelectedItem = cfg.HeatingLoadUnit;
        AirflowUnitBox.SelectedItem = cfg.AirflowUnit;
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        PopulateFields(LoadImportConfig.CreateDefault());
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var cfg = new LoadImportConfig
        {
            CoolingLoadParameter = CoolingParamBox.Text.Trim(),
            HeatingLoadParameter = HeatingParamBox.Text.Trim(),
            AirflowParameter = AirflowParamBox.Text.Trim(),
            CoolingLoadUnit = CoolingUnitBox.SelectedItem is LoadUnit cu ? cu : LoadUnit.MBH,
            HeatingLoadUnit = HeatingUnitBox.SelectedItem is LoadUnit hu ? hu : LoadUnit.MBH,
            AirflowUnit = AirflowUnitBox.SelectedItem is AirflowUnit au ? au : AirflowUnit.CFM
        };

        LoadImportConfigManager.Save(_doc, cfg);
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
