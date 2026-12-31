using Zidimi.Core.Mvvm;

namespace Zidimi.DownloadManager.ViewModels;

public sealed class SiteLoginRow : ObservableObject
{
    private string _pattern = string.Empty;
    private string _username = string.Empty;
    private string _password = string.Empty;

    public string Pattern { get => _pattern; set => SetProperty(ref _pattern, value); }

    public string Username { get => _username; set => SetProperty(ref _username, value); }

    public string Password { get => _password; set => SetProperty(ref _password, value); }
}
