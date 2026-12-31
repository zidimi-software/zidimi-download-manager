using System.Windows;
using System.Windows.Controls;
using Zidimi.DownloadManager.ViewModels;

namespace Zidimi.DownloadManager;

/// <summary>Scheduler window, matching docs/ui_template/code/Scheduler.dc.html.</summary>
public partial class SchedulerWindow : Zidimi.UI.Wpf.Controls.Window.ZidimiWindow
{
    private readonly SchedulerViewModel _viewModel;

    public SchedulerWindow(SchedulerViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += (_, _) => _viewModel.RefreshQueueFiles();
        Closed += (_, _) => _viewModel.Apply();
    }

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string tag })
        {
            return;
        }

        var isSchedule = tag == "schedule";
        SchedulePanel.Visibility = isSchedule ? Visibility.Visible : Visibility.Collapsed;
        FilesPanel.Visibility = isSchedule ? Visibility.Collapsed : Visibility.Visible;
        if (!isSchedule)
        {
            _viewModel.RefreshQueueFiles();
        }
    }
}
