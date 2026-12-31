using System.Windows;
using Zidimi.Core.Localization;
using Zidimi.DownloadManager.Services;
using Zidimi.UI.Wpf.Services.Localization;

namespace Zidimi.DownloadManager.Localization;

/// <summary>
/// Bridges INI-format .lng files into WPF resources. Product strings are exposed
/// as <c>Lng.Section.Key</c> application resources so XAML can consume them with
/// DynamicResource, while code can use <see cref="this[string]"/> lookups.
/// </summary>
public sealed class LocalizationManager
{
    private readonly ILanguageService _languages;
    private readonly IWpfLocalizationService _wpfLocalization;
    private ResourceDictionary? _appliedDictionary;

    public LocalizationManager(ILanguageService languages, IWpfLocalizationService wpfLocalization)
    {
        _languages = languages;
        _wpfLocalization = wpfLocalization;
        _languages.LanguageChanged += OnLanguageChanged;
    }

    public IReadOnlyList<LanguageInfo> AvailableLanguages => _languages.AvailableLanguages;

    public string CurrentLanguageCode => _languages.CurrentLanguage.Code;

    public string CurrentLanguageName => string.Equals(
        _languages.CurrentLanguage.Code,
        _languages.CurrentLanguage.EnglishName,
        StringComparison.OrdinalIgnoreCase)
        ? _languages.CurrentLanguage.NativeName
        : $"{_languages.CurrentLanguage.NativeName} ({_languages.CurrentLanguage.EnglishName})";

    public event EventHandler<LanguageInfo>? LanguageChanged;

    public string this[string key] => _languages[key];

    public string Get(string key, params object[] args) => _languages.GetString(key, args);

    public async Task InitializeAsync(string preferredLanguageCode, CancellationToken cancellationToken = default)
    {
        await _languages
            .LoadLanguagesAsync(AppPaths.LanguagesFolder, "en-US", cancellationToken)
            .ConfigureAwait(true);

        if (_languages.AvailableLanguages.Count == 0)
        {
            return;
        }

        var preferred = _languages.AvailableLanguages.FirstOrDefault(language =>
            language.Code.Equals(preferredLanguageCode, StringComparison.OrdinalIgnoreCase));

        SetLanguage(preferred?.Code ?? _languages.AvailableLanguages[0].Code);
    }

    public void SetLanguage(string languageCode) => _languages.SetLanguage(languageCode);

    private void OnLanguageChanged(object? sender, LanguageInfo language)
    {
        var application = Application.Current;

        if (application is not null)
        {
            ApplyProductDictionary(application, language);
            ApplySdkStrings(language.Code);
        }

        LanguageChanged?.Invoke(this, language);
    }

    private void ApplyProductDictionary(Application application, LanguageInfo language)
    {
        Dictionary<string, string> values;

        try
        {
            values = IniLanguageParser.ParseFileAsync(language.FilePath).GetAwaiter().GetResult();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        var dictionary = new ResourceDictionary();

        foreach (var (key, value) in values)
        {
            if (key.StartsWith("Lng.", StringComparison.OrdinalIgnoreCase))
            {
                dictionary[key] = value;
            }
        }

        var merged = application.Resources.MergedDictionaries;

        if (_appliedDictionary is not null)
        {
            merged.Remove(_appliedDictionary);
        }

        merged.Add(dictionary);
        _appliedDictionary = dictionary;
    }

    private void ApplySdkStrings(string cultureCode)
    {
        try
        {
            _wpfLocalization.SetCulture(cultureCode);
        }
        catch (Exception exception) when (exception is ArgumentException or UriFormatException or IOException)
        {
            // The SDK may not ship a dictionary for a user-provided language; product
            // strings above still switch, SDK-internal strings keep the previous culture.
        }
    }
}
