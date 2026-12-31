using Zidimi.Core.Settings;
using Zidimi.DownloadManager.Models;

namespace Zidimi.DownloadManager.Services;

public sealed class SettingsService
{
    private readonly JsonSettingsStore _store;

    public SettingsService()
    {
        AppPaths.EnsureRoot();
        _store = new JsonSettingsStore(AppPaths.SettingsFile);
    }

    public AppSettings Settings { get; private set; } = new();

    public event EventHandler? Saved;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _store.LoadAsync(cancellationToken).ConfigureAwait(false);
        Settings = _store.Get(nameof(Settings), new AppSettings());
    }

    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        _store.Set(nameof(Settings), Settings);
        await _store.SaveAsync(cancellationToken).ConfigureAwait(false);
        Saved?.Invoke(this, EventArgs.Empty);
    }
}
