using System.Collections.ObjectModel;
using System.Windows;
using Microsoft.Win32;
using Zidimi.DownloadManager.Models;
using Zidimi.UI.Wpf.Services.Themes;
using Zidimi.Windows.Registry;
using AppTheme = Zidimi.UI.Wpf.Services.Themes.AppTheme;
using ThemeMode = Zidimi.DownloadManager.Models.ThemeMode;

namespace Zidimi.DownloadManager.Services;

/// <summary>
/// Applies the product palette on top of the SDK theme dictionaries and
/// supports the Auto mode by following the Windows personalization setting.
/// </summary>
public sealed class ThemeManager : IDisposable
{
    private const string DarkThemeUri =
        "pack://application:,,,/Zidimi.UI.Wpf;component/Themes/Dark.xaml";

    private const string LightThemeUri =
        "pack://application:,,,/Zidimi.UI.Wpf;component/Themes/Light.xaml";

    private const string DarkPaletteUri =
        "pack://application:,,,/Zidimi.DownloadManager;component/Themes/Dark.xaml";

    private const string LightPaletteUri =
        "pack://application:,,,/Zidimi.DownloadManager;component/Themes/Light.xaml";

    private const string PersonalizePath =
        @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private const string AppsUseLightThemeValue = "AppsUseLightTheme";

    private readonly IRegistryService _registry;
    private ThemeMode _mode = ThemeMode.Auto;
    private AppTheme? _lastEffective;

    public ThemeManager(IRegistryService registry)
    {
        _registry = registry;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    /// <summary>The user-selected mode (Light, Dark or Auto).</summary>
    public ThemeMode Mode => _mode;

    /// <summary>The theme actually rendered (Auto resolved against the OS setting).</summary>
    public AppTheme EffectiveTheme => _lastEffective ?? ResolveEffective();

    public event EventHandler<AppTheme>? EffectiveThemeChanged;

    public void Apply(ThemeMode mode)
    {
        _mode = mode;
        ApplyEffective(ResolveEffective());
    }

    private void ApplyEffective(AppTheme theme)
    {
        var application = Application.Current;

        if (application is not null)
        {
            ReplaceSdkTheme(application, theme);
            ApplyPaletteOverrides(application, theme);
        }

        var changed = _lastEffective != theme;
        _lastEffective = theme;

        if (changed)
        {
            EffectiveThemeChanged?.Invoke(this, theme);
        }
    }

    private AppTheme ResolveEffective()
    {
        if (_mode == ThemeMode.Dark)
        {
            return AppTheme.Dark;
        }

        if (_mode == ThemeMode.Light)
        {
            return AppTheme.Light;
        }

        return IsSystemLightTheme() ? AppTheme.Light : AppTheme.Dark;
    }

    private bool IsSystemLightTheme()
    {
        var result = _registry.ReadDword(
            RegistryHive.CurrentUser,
            PersonalizePath,
            AppsUseLightThemeValue);

        return result.Succeeded && result.ValueExists && result.Value == 1;
    }

    private static void ReplaceSdkTheme(Application application, AppTheme theme)
    {
        var dictionaries = application.Resources.MergedDictionaries;
        var replacement = new ResourceDictionary
        {
            Source = new Uri(
                theme == AppTheme.Dark ? DarkThemeUri : LightThemeUri,
                UriKind.Absolute)
        };

        var index = FindSdkThemeIndex(dictionaries);

        if (index >= 0)
        {
            dictionaries[index] = replacement;
        }
        else
        {
            dictionaries.Insert(0, replacement);
        }
    }

    private static int FindSdkThemeIndex(Collection<ResourceDictionary> dictionaries)
    {
        for (var index = 0; index < dictionaries.Count; index++)
        {
            var source = dictionaries[index].Source?.OriginalString;

            if (source is null)
            {
                continue;
            }

            if (source.EndsWith("/Themes/Dark.xaml", StringComparison.OrdinalIgnoreCase)
                || source.EndsWith("/Themes/Light.xaml", StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>
    /// Copies every palette entry directly into the application resources so
    /// they win over any merged dictionary regardless of merge order.
    /// </summary>
    private static void ApplyPaletteOverrides(Application application, AppTheme theme)
    {
        var palette = new ResourceDictionary
        {
            Source = new Uri(
                theme == AppTheme.Dark ? DarkPaletteUri : LightPaletteUri,
                UriKind.Absolute)
        };

        var resources = application.Resources;

        foreach (var key in palette.Keys)
        {
            resources[key] = palette[key];
        }
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (_mode != ThemeMode.Auto)
        {
            return;
        }

        var dispatcher = Application.Current?.Dispatcher;

        if (dispatcher is null || dispatcher.CheckAccess())
        {
            ApplyEffective(ResolveEffective());
        }
        else
        {
            _ = dispatcher.BeginInvoke(new Action(() => ApplyEffective(ResolveEffective())));
        }
    }

    public void Dispose()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }
}
