using System.Windows;
using Zidimi.DownloadManager.ViewModels;

namespace Zidimi.DownloadManager;

/// <summary>
/// Standalone settings window (replaces the former modal dialog). Owns its
/// SettingsViewModel for the lifetime of the window; Save/Cancel close it.
/// </summary>
public partial class SettingsWindow : Zidimi.UI.Wpf.Controls.Window.ZidimiWindow
{
    private readonly SettingsViewModel _viewModel;

    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;

        DataContext = _viewModel;
        _viewModel.CloseRequested += OnViewModelCloseRequested;
    }

    private void OnViewModelCloseRequested(object? sender, bool saved)
    {
        Close();
    }

    private void OnSettingsSaveClick(object sender, RoutedEventArgs e) =>
        _viewModel.SaveCommand.Execute(null);

    private void OnSettingsCancelClick(object sender, RoutedEventArgs e) =>
        Close();

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.CloseRequested -= OnViewModelCloseRequested;
        base.OnClosed(e);
    }
}
