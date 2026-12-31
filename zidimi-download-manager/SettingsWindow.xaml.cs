using System.ComponentModel;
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
    private bool _syncingPassword;

    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;

        DataContext = _viewModel;
        _viewModel.CloseRequested += OnViewModelCloseRequested;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        _syncingPassword = true;
        ProxyPasswordBox.Password = _viewModel.ProxyPassword;
        _syncingPassword = false;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.ProxyPassword) && !_syncingPassword)
        {
            _syncingPassword = true;
            ProxyPasswordBox.Password = _viewModel.ProxyPassword;
            _syncingPassword = false;
        }
    }

    private void OnProxyPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (!_syncingPassword)
        {
            _viewModel.ProxyPassword = ProxyPasswordBox.Password;
        }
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
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        base.OnClosed(e);
    }
}
