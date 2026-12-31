using Microsoft.Win32;

namespace Zidimi.DownloadManager.Services;

/// <summary>One-click install of the native-messaging host manifest for Chromium and Firefox browsers.</summary>
public static class NativeHostRegistry
{
    /// <summary>Extension ID derived from the "key" field of extension/manifest.json.</summary>
    public const string ExtensionId = "hfjjnimlaokjifogddhgoeocjahdgjjm";

    public static string ManifestFolder =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zidimi", "DownloadManager", "native-host");

    public static string ManifestPath => Path.Combine(ManifestFolder, AppInterop.NativeHostName + ".json");

    public static (bool Ok, string Message) Install()
    {
        try
        {
            var exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Zidimi.DownloadManager.exe");
            Directory.CreateDirectory(ManifestFolder);

            var chromeManifest = $$"""
            {
              "name": "{{AppInterop.NativeHostName}}",
              "description": "Zidimi Download Manager native host",
              "path": {{System.Text.Json.JsonSerializer.Serialize(exe)}},
              "type": "stdio",
              "allowed_origins": ["chrome-extension://{{ExtensionId}}/"]
            }
            """;
            File.WriteAllText(ManifestPath, chromeManifest);

            var firefoxManifest = chromeManifest.Replace(
                $"\"allowed_origins\": [\"chrome-extension://{ExtensionId}/\"]",
                $"\"allowed_extensions\": [\"zidimi-download-manager@zidimi.app\"]");
            var firefoxPath = Path.Combine(ManifestFolder, AppInterop.NativeHostName + ".firefox.json");
            File.WriteAllText(firefoxPath, firefoxManifest);

            var chromiumBrowsers = new[]
            {
                @"Software\Google\Chrome\NativeMessagingHosts",
                @"Software\Microsoft\Edge\NativeMessagingHosts",
                @"Software\Chromium\NativeMessagingHosts",
                @"Software\BraveSoftware\Brave-Browser\NativeMessagingHosts",
                @"Software\Vivaldi\NativeMessagingHosts",
                @"Software\Opera Software\NativeMessagingHosts"
            };

            foreach (var root in chromiumBrowsers)
            {
                using var key = Registry.CurrentUser.CreateSubKey($@"{root}\{AppInterop.NativeHostName}");
                key?.SetValue(string.Empty, ManifestPath);
            }

            using (var firefox = Registry.CurrentUser.CreateSubKey(
                       $@"Software\Mozilla\NativeMessagingHosts\{AppInterop.NativeHostName}"))
            {
                firefox?.SetValue(string.Empty, firefoxPath);
            }

            return (true, ExtensionId);
        }
        catch (Exception exception)
        {
            return (false, exception.Message);
        }
    }
}
