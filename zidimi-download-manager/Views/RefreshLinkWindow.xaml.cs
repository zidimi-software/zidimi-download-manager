using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using Zidimi.DownloadManager.Localization;
using Zidimi.DownloadManager.ViewModels;

namespace Zidimi.DownloadManager.Views;

/// <summary>Expired-link recovery window, matching docs/ui_template/code/RefreshLink.dc.html.</summary>
public partial class RefreshLinkWindow : Zidimi.UI.Wpf.Controls.Window.ZidimiWindow
{
    private readonly DownloadItemViewModel _item;
    private readonly LocalizationManager _loc;
    private readonly Action<string> _applyUrl;
    private readonly Action _openSourcePage;

    public RefreshLinkWindow(DownloadItemViewModel item, LocalizationManager loc, Action<string> applyUrl, Action openSourcePage)
    {
        InitializeComponent();
        _item = item;
        _loc = loc;
        _applyUrl = applyUrl;
        _openSourcePage = openSourcePage;

        var percent = Math.Clamp((int)Math.Round(item.ProgressPercent), 0, 100);
        LeadText.Inlines.Clear();
        LeadText.Inlines.Add(new Run(item.FileName) { FontWeight = FontWeights.SemiBold });
        LeadText.Inlines.Add(new Run(" " + string.Format(loc["Dialogs.RefreshLink.Message"], percent)));
        StatusText.Text = loc["Dialogs.RefreshLink.Waiting"];
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

    private void OnPasteClick(object sender, RoutedEventArgs e)
    {
        var text = Clipboard.ContainsText() ? Clipboard.GetText().Trim() : string.Empty;
        if (Uri.TryCreate(text, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            _applyUrl(text);
            Close();
            return;
        }

        StatusText.Text = _loc["Dialogs.RefreshLink.InvalidClipboard"];
    }

    private void OnOpenPageClick(object sender, RoutedEventArgs e) => _openSourcePage();
}
