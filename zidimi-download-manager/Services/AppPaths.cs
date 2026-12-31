namespace Zidimi.DownloadManager.Services;

public static class AppPaths
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Zidimi",
        "DownloadManager");

    public static string SettingsFile => Path.Combine(Root, "settings.json");

    public static string DownloadsFile => Path.Combine(Root, "downloads.json");

    public static string LanguagesFolder => Path.Combine(AppContext.BaseDirectory, "Languages");

    public static void EnsureRoot() => Directory.CreateDirectory(Root);
}
