using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zidimi.Core.Localization;
using Zidimi.DownloadManager.Localization;
using Zidimi.UI.Wpf.Controls.Menu;
using Zidimi.UI.Wpf.Controls.NotifyIcon;

namespace Zidimi.DownloadManager.Services;

/// <summary>Tray icon and context menu, matching docs/ui_template/code/TrayMenu.dc.html.</summary>
public sealed class TrayService : IDisposable
{
    private readonly ZidimiNotifyIcon _notifyIcon;
    private readonly Window _mainWindow;
    private readonly LocalizationManager? _localization;
    private readonly Action _onAddRequested;
    private readonly Action _onPauseAllRequested;
    private readonly Action _onResumeAllRequested;
    private readonly Action _onExitRequested;
    private readonly Action _onSettingsRequested;
    private readonly Action _onToggleSpeedLimitRequested;
    private readonly Func<string>? _summaryProvider;
    private readonly Func<string>? _speedLimitProvider;

    public TrayService(
        Window mainWindow,
        LocalizationManager? localization,
        Action onAddRequested,
        Action onPauseAllRequested,
        Action onResumeAllRequested,
        Action onExitRequested,
        Action? onSettingsRequested = null,
        Action? onToggleSpeedLimitRequested = null,
        Func<string>? summaryProvider = null,
        Func<string>? speedLimitProvider = null)
    {
        _mainWindow = mainWindow;
        _localization = localization;
        _onAddRequested = onAddRequested;
        _onPauseAllRequested = onPauseAllRequested;
        _onResumeAllRequested = onResumeAllRequested;
        _onExitRequested = onExitRequested;
        _onSettingsRequested = onSettingsRequested ?? (() => { });
        _onToggleSpeedLimitRequested = onToggleSpeedLimitRequested ?? (() => { });
        _summaryProvider = summaryProvider;
        _speedLimitProvider = speedLimitProvider;

        _notifyIcon = new ZidimiNotifyIcon
        {
            TooltipText = "Zidimi Download Manager",
            Icon = mainWindow.Icon
        };

        _notifyIcon.DoubleClick += (_, _) => RestoreWindow();
        _notifyIcon.Menu = BuildContextMenu();
        _notifyIcon.Register();

        if (_localization is not null)
        {
            _localization.LanguageChanged += OnLanguageChanged;
        }
    }

    private void OnLanguageChanged(object? sender, LanguageInfo language)
    {
        _notifyIcon.Menu = BuildContextMenu();
    }

    private ContextMenu BuildContextMenu()
    {
        var menu = new ZidimiContextMenu();

        // Header: current total speed and running count.
        var summary = _summaryProvider?.Invoke() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(summary))
        {
            menu.Items.Add(new ZidimiMenuItem
            {
                Header = summary,
                FontWeight = FontWeights.SemiBold,
                IsEnabled = false
            });
            menu.Items.Add(new ZidimiMenuSeparator());
        }

        var openItem = new ZidimiMenuItem
        {
            Header = GetText("Tray.Open", "Mở Zidimi Download Manager"),
            FontWeight = FontWeights.SemiBold
        };
        openItem.Click += (_, _) => RestoreWindow();
        menu.Items.Add(openItem);

        var addItem = new ZidimiMenuItem
        {
            Header = GetText("Tray.Add", "Thêm liên kết…"),
            InputGestureText = "Ctrl+N"
        };
        addItem.Click += (_, _) =>
        {
            RestoreWindow();
            _onAddRequested();
        };
        menu.Items.Add(addItem);

        menu.Items.Add(new ZidimiMenuSeparator());

        var pauseAllItem = new ZidimiMenuItem
        {
            Header = GetText("Tray.PauseAll", "Tạm dừng tất cả")
        };
        pauseAllItem.Click += (_, _) => _onPauseAllRequested();
        menu.Items.Add(pauseAllItem);

        var resumeAllItem = new ZidimiMenuItem
        {
            Header = GetText("Tray.ResumeAll", "Tiếp tục tất cả")
        };
        resumeAllItem.Click += (_, _) => _onResumeAllRequested();
        menu.Items.Add(resumeAllItem);

        var speedItem = new ZidimiMenuItem
        {
            Header = GetText("Tray.SpeedLimit", "Giới hạn tốc độ"),
            InputGestureText = _speedLimitProvider?.Invoke()
        };
        speedItem.Click += (_, _) => _onToggleSpeedLimitRequested();
        menu.Items.Add(speedItem);

        menu.Items.Add(new ZidimiMenuSeparator());

        var settingsItem = new ZidimiMenuItem
        {
            Header = GetText("Tray.Settings", "Cài đặt")
        };
        settingsItem.Click += (_, _) =>
        {
            RestoreWindow();
            _onSettingsRequested();
        };
        menu.Items.Add(settingsItem);

        var exitItem = new ZidimiMenuItem
        {
            Header = GetText("Tray.Exit", "Thoát")
        };
        exitItem.Click += (_, _) => _onExitRequested();
        menu.Items.Add(exitItem);

        return menu;
    }

    private string GetText(string key, string fallback)
    {
        if (_localization is null) return fallback;
        var text = _localization[key];
        return string.IsNullOrWhiteSpace(text) || text == key ? fallback : text;
    }

    public void RestoreWindow()
    {
        _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }
        _mainWindow.Activate();
    }

    public void UpdateTooltip(string text)
    {
        _notifyIcon.TooltipText = string.IsNullOrWhiteSpace(text)
            ? "Zidimi Download Manager"
            : $"Zidimi - {text}";
    }

    public void ShowBalloon(string title, string message, BalloonTipIcon icon = BalloonTipIcon.Info, int timeoutMs = 3000)
    {
        try
        {
            _notifyIcon.ShowBalloonTip(title, message, icon, timeoutMs);
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        _notifyIcon.Unregister();
        _notifyIcon.Dispose();
    }
}
