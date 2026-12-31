using System.Net;
using MonoTorrent;
using MonoTorrent.Client;
using MonoTorrent.Connections;
using Zidimi.DownloadManager.Models;

namespace Zidimi.DownloadManager.Services;

/// <summary>
/// Shares one MonoTorrent engine between all torrent downloads. The engine is
/// rebuilt only when a setting that affects it (port, DHT, encryption, upload
/// limit) changes.
/// </summary>
public static class TorrentRuntime
{
    private static readonly object Gate = new();
    private static ClientEngine? _engine;
    private static string _signature = string.Empty;

    public static string CacheDirectory => Path.Combine(AppPaths.Root, "torrent-cache");

    public static ClientEngine GetEngine(AppSettings? settings)
    {
        settings ??= new AppSettings();

        lock (Gate)
        {
            var signature = string.Join(
                "|",
                settings.TorrentEncryption,
                settings.TorrentDht,
                settings.TorrentListenPort,
                settings.TorrentUploadLimitKBps);

            if (_engine is not null && _signature == signature)
            {
                return _engine;
            }

            if (_engine is not null)
            {
                try
                {
                    _engine.Dispose();
                }
                catch (Exception)
                {
                    // Old engine may already be stopping; a new one is created anyway.
                }

                _engine = null;
            }

            Directory.CreateDirectory(CacheDirectory);

            var port = Math.Clamp(settings.TorrentListenPort, 1024, 65535);

            var builder = new EngineSettingsBuilder
            {
                AllowPortForwarding = false,
                AllowLocalPeerDiscovery = false,
                AutoSaveLoadDhtCache = settings.TorrentDht,
                AutoSaveLoadFastResume = true,
                AutoSaveLoadMagnetLinkMetadata = true,
                CacheDirectory = CacheDirectory,
                UsePartialFiles = true,
                MaximumUploadRate = settings.TorrentUploadLimitKBps > 0
                    ? settings.TorrentUploadLimitKBps * 1024
                    : 0,
                ListenEndPoints = new Dictionary<string, IPEndPoint>
                {
                    ["ipv4"] = new IPEndPoint(IPAddress.Any, port)
                },
                DhtEndPoint = settings.TorrentDht ? new IPEndPoint(IPAddress.Any, port) : null
            };

            builder.AllowedEncryption = settings.TorrentEncryption
                ? new List<EncryptionType>
                {
                    EncryptionType.PlainText,
                    EncryptionType.RC4Header,
                    EncryptionType.RC4Full
                }
                : new List<EncryptionType> { EncryptionType.PlainText };

            _engine = new ClientEngine(builder.ToSettings());
            _signature = signature;
            return _engine;
        }
    }

    /// <summary>Stops and disposes the shared engine (called when the app exits).</summary>
    public static void Shutdown()
    {
        lock (Gate)
        {
            if (_engine is null)
            {
                return;
            }

            try
            {
                _engine.StopAllAsync().GetAwaiter().GetResult();
                _engine.Dispose();
            }
            catch (Exception)
            {
                // Shutdown must not block application exit.
            }

            _engine = null;
            _signature = string.Empty;
        }
    }

}
