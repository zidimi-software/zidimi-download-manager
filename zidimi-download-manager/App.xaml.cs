using System.Windows;
using Zidimi.DownloadManager.Localization;
using Zidimi.DownloadManager.Models;
using Zidimi.DownloadManager.Services;
using Zidimi.DownloadManager.ViewModels;
using ThemeMode = Zidimi.DownloadManager.Models.ThemeMode;
using Zidimi.UI.Wpf.Services.Localization;
using Zidimi.Windows.Registry;
using Zidimi.Windows.Shell;

namespace Zidimi.DownloadManager;

public partial class App : Application
{
    private static MainWindow? _mainWindow;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Browser launches the exe as a native-messaging host: run the headless relay.
        if (AppInterop.IsNativeHostInvocation(e.Args))
        {
            var hostExitCode = await NativeHost.RunAsync().ConfigureAwait(true);
            Shutdown(hostExitCode);
            return;
        }

        try
        {
            var registry = new RegistryService();
            var themeManager = new ThemeManager(registry);
            var settings = new SettingsService();
            await settings.LoadAsync().ConfigureAwait(true);

            var localization = new LocalizationManager(
                new Zidimi.Core.Localization.LanguageService(),
                new WpfLocalizationService());
            await localization.InitializeAsync(settings.Settings.LanguageCode).ConfigureAwait(true);

            themeManager.Apply(settings.Settings.ThemeMode);

            var languageOverride = Environment.GetEnvironmentVariable("ZDM_LANG");

            if (!string.IsNullOrWhiteSpace(languageOverride))
            {
                localization.SetLanguage(languageOverride);
            }

            var themeOverride = Environment.GetEnvironmentVariable("ZDM_THEME");

            if (!string.IsNullOrWhiteSpace(themeOverride) &&
                Enum.TryParse<ThemeMode>(themeOverride, true, out var overrideMode))
            {
                themeManager.Apply(overrideMode);
            }

            var engine = new DownloadEngine(AppSettings.DefaultUserAgent);
            engine.AttachSettings(settings.Settings);
            var store = new DownloadStore();
            var folderPicker = new ShellFolderPicker();

            var viewModel = new MainViewModel(engine, settings, localization, themeManager, store);
            viewModel.AttachEngine();
            await viewModel.InitializeAsync().ConfigureAwait(true);

            _mainWindow = new MainWindow(viewModel, settings, engine, localization, themeManager, folderPicker);
            MainWindow = _mainWindow;

            if (settings.Settings.StartMinimizedToTray)
            {
                _mainWindow.WindowState = WindowState.Minimized;
                _mainWindow.Show();
                _mainWindow.Hide();
            }
            else
            {
                _mainWindow.Show();
            }

            StartInterprocessServer(viewModel, settings, localization);

            var screenshotPath = Environment.GetEnvironmentVariable("ZDM_SCREENSHOT");

            // QA hook: show in-app toasts and keep the app alive so an external
            // screen capture can verify them (Popups are invisible to
            // RenderTargetBitmap). No effect in normal usage.
            var toastHook = Environment.GetEnvironmentVariable("ZDM_TOAST");

            if (toastHook is not null)
            {
                _mainWindow.Topmost = true;

                _ = Dispatcher.InvokeAsync(async () =>
                {
                    await Task.Delay(1200).ConfigureAwait(true);

                    viewModel.ShowToast(
                        "Big-buck-bunny-trailer-1080p.mp4",
                        localization["Messages.ReceivedFromBrowser"],
                        "Icon.Status.CheckCircle.Outline",
                        "SuccessBrush");

                    await Task.Delay(600).ConfigureAwait(true);

                    viewModel.ShowToast(
                        "Download link copied",
                        "https://example.com/files/archive-part-2.zip",
                        "Icon.Action.Copy",
                        "AccentBrush");
                });
            }

            // Automated QA hooks (no effect in normal usage).
            var testUrl = Environment.GetEnvironmentVariable("ZDM_TEST_URL");

            if (!string.IsNullOrWhiteSpace(testUrl))
            {
                viewModel.AddDownload(new DownloadItem
                {
                    Url = testUrl,
                    FolderPath = Path.GetTempPath()
                });
            }

            if (!string.IsNullOrWhiteSpace(screenshotPath))
            {
                await _mainWindow
                    .CaptureDebugScreenshotAsync(
                        screenshotPath,
                        Environment.GetEnvironmentVariable("ZDM_DIALOG"))
                    .ConfigureAwait(true);
            }
        }
        catch (Exception exception)
        {
            var logPath = Environment.GetEnvironmentVariable("ZDM_LOG");
            if (!string.IsNullOrWhiteSpace(logPath))
            {
                File.WriteAllText(logPath, exception.ToString());
                Shutdown(1);
                return;
            }

            MessageBox.Show(
                exception.ToString(),
                "Zidimi Download Manager",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _interprocessCts?.Cancel();
        _mainWindow?.PersistOnExit();
        base.OnExit(e);
    }

    // ------------------------------------------------------------ browser extension bridge

    private static CancellationTokenSource? _interprocessCts;

    private static void StartInterprocessServer(
        MainViewModel viewModel,
        SettingsService settings,
        Localization.LocalizationManager localization)
    {
        _interprocessCts = new CancellationTokenSource();
        var server = new InterprocessServer(request =>
            HandleInteropRequest(request, viewModel, settings, localization));
        _ = Task.Run(() => server.RunAsync(_interprocessCts.Token));
    }

    private static InteropResponse HandleInteropRequest(
        InteropRequest request,
        MainViewModel viewModel,
        SettingsService settings,
        Localization.LocalizationManager localization)
    {
        switch (request.Type)
        {
            case "ping":
                return new InteropResponse { Ok = true, Version = AppInterop.AppVersion };

            case "add":
                var url = request.Url?.Trim();

                if (!AppInterop.IsValidHttpUrl(url))
                {
                    return new InteropResponse { Ok = false, Error = "A valid http(s) url is required." };
                }

                var folder = string.IsNullOrWhiteSpace(request.Folder)
                    ? settings.Settings.DownloadFolder
                    : request.Folder!;

                // The handler runs on a pipe thread; the view-model is UI-bound.
                Application.Current.Dispatcher.Invoke(() =>
                {
                    var item = new DownloadItem { Url = url!, FolderPath = folder };
                    if (!string.IsNullOrWhiteSpace(request.Queue))
                    {
                        item.Queue = request.Queue!;
                    }

                    if (!string.IsNullOrWhiteSpace(request.Quality) && Services.VideoDetector.TryParse(url, out _, out _))
                    {
                        var quality = request.Quality!.Trim().ToLowerInvariant();
                        var audio = quality == "audio";
                        var height = int.TryParse(quality.TrimEnd('p'), out var h) ? h : 1080;
                        item.IsVideo = true;
                        item.VideoFormatSelector = audio ? "bestaudio/best" : $"bestvideo[height<={height}]+bestaudio/best[height<={height}]/best";
                        item.VideoQualityLabel = audio ? "Âm thanh" : $"MP4 · {height}p";
                        item.FileName = (item.FileName.Length > 0 ? Path.GetFileNameWithoutExtension(item.FileName) : "video") + (audio ? ".mp3" : ".mp4");
                    }

                    viewModel.AddDownload(item);
                    viewModel.ShowToast(
                        url!,
                        localization["Messages.ReceivedFromBrowser"],
                        "Icon.Navigation.Browser",
                        "AccentBrush");
                });

                return new InteropResponse { Ok = true, Version = AppInterop.AppVersion };

            case "open":
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (_mainWindow is null)
                    {
                        return;
                    }

                    _mainWindow.Show();
                    if (_mainWindow.WindowState == WindowState.Minimized)
                    {
                        _mainWindow.WindowState = WindowState.Normal;
                    }

                    _mainWindow.Activate();
                });

                return new InteropResponse { Ok = true, Version = AppInterop.AppVersion };

            default:
                return new InteropResponse { Ok = false, Error = $"Unknown request type '{request.Type}'." };
        }
    }
}
