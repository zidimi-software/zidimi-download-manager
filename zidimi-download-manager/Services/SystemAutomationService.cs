using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32;
using Zidimi.DownloadManager.Models;

namespace Zidimi.DownloadManager.Services;

public static class SystemAutomationService
{
    private const string RunRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "ZidimiDownloadManager";

    [DllImport("Powrprof.dll", SetLastError = true)]
    private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool LockWorkStation();

    /// <summary>Runs the configured after-queue action.</summary>
    public static void RunQueueAction(QueueAfterAction action, string command)
    {
        switch (action)
        {
            case QueueAfterAction.Sleep:
                SleepComputer();
                break;
            case QueueAfterAction.Hibernate:
                HibernateComputer();
                break;
            case QueueAfterAction.Shutdown:
                ShutdownComputer();
                break;
            case QueueAfterAction.Lock:
                LockComputer();
                break;
            case QueueAfterAction.ExitApp:
                try { System.Windows.Application.Current?.Shutdown(); } catch { }
                break;
            case QueueAfterAction.RunCommand:
                RunCommand(command);
                break;
            case QueueAfterAction.Sound:
                try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
                break;
        }
    }

    public static void LockComputer()
    {
        try { LockWorkStation(); } catch { }
    }

    public static void RunCommand(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c " + command,
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
        catch
        {
        }
    }

    public static bool IsStartWithWindowsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, false);
            return key?.GetValue(AppName) != null;
        }
        catch
        {
            return false;
        }
    }

    public static void SetStartWithWindows(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, true);
            if (key == null)
            {
                return;
            }

            if (enable)
            {
                var exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
                if (!string.IsNullOrWhiteSpace(exePath))
                {
                    key.SetValue(AppName, $"\"{exePath}\"");
                }
            }
            else
            {
                key.DeleteValue(AppName, false);
            }
        }
        catch
        {
            // Silently handle registry access restrictions if any
        }
    }

    public static void ShutdownComputer()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "shutdown",
                Arguments = "/s /t 60 /c \"Zidimi: Tải hoàn tất, máy tính sẽ tắt sau 60 giây.\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
        catch
        {
        }
    }

    public static void SleepComputer()
    {
        try
        {
            SetSuspendState(false, true, false);
        }
        catch
        {
        }
    }

    public static void HibernateComputer()
    {
        try
        {
            SetSuspendState(true, true, false);
        }
        catch
        {
        }
    }

    public static async Task<string> ComputeHashAsync(
        string filePath,
        string algorithm,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
        {
            return string.Empty;
        }

        using HashAlgorithm hasher = algorithm.ToUpperInvariant() switch
        {
            "MD5" => MD5.Create(),
            "SHA1" => SHA1.Create(),
            "SHA256" or _ => SHA256.Create()
        };

        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            useAsync: true);

        var hashBytes = await hasher.ComputeHashAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexStringLower(hashBytes);
    }

    public static void RunAntivirus(string programPath, string arguments, string filePath)
    {
        if (string.IsNullOrWhiteSpace(programPath) || !File.Exists(programPath))
        {
            return;
        }

        try
        {
            var formattedArgs = arguments.Replace("{file}", filePath, StringComparison.OrdinalIgnoreCase);
            Process.Start(new ProcessStartInfo
            {
                FileName = programPath,
                Arguments = formattedArgs,
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
        catch
        {
        }
    }
}
