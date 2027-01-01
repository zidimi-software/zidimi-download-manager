using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace Zidimi.DownloadManager.Views;

public partial class ToastCard : INotifyPropertyChanged
{
    private string _toastTitle = string.Empty;
    private string _toastMessage = string.Empty;
    private string _toastIconKey = "Icon.Status.Info";
    private string _toastBrushKey = "AccentBrush";

    /// <summary>Raised when the user clicks the close (×) button.</summary>
    public event EventHandler? CloseRequested;

    public event EventHandler? ActionRequested;

    public event EventHandler? SecondaryActionRequested;

    private string _toastActionText = string.Empty;
    private string _toastSecondaryActionText = string.Empty;

    public string ToastActionText
    {
        get => _toastActionText;
        set
        {
            _toastActionText = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ToastActionText)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ToastActionVisibility)));
        }
    }

    public string ToastSecondaryActionText
    {
        get => _toastSecondaryActionText;
        set
        {
            _toastSecondaryActionText = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ToastSecondaryActionText)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ToastSecondaryActionVisibility)));
        }
    }

    public Visibility ToastActionVisibility =>
        string.IsNullOrEmpty(ToastActionText) ? Visibility.Collapsed : Visibility.Visible;

    public Visibility ToastSecondaryActionVisibility =>
        string.IsNullOrEmpty(ToastSecondaryActionText) ? Visibility.Collapsed : Visibility.Visible;

    private void OnActionClick(object sender, RoutedEventArgs e) =>
        ActionRequested?.Invoke(this, EventArgs.Empty);

    private void OnSecondaryActionClick(object sender, RoutedEventArgs e) =>
        SecondaryActionRequested?.Invoke(this, EventArgs.Empty);

    public ToastCard()
    {
        InitializeComponent();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) =>
        CloseRequested?.Invoke(this, EventArgs.Empty);

    public event PropertyChangedEventHandler? PropertyChanged;

    public string ToastTitle
    {
        get => _toastTitle;
        set
        {
            _toastTitle = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ToastTitle)));
        }
    }

    public string ToastMessage
    {
        get => _toastMessage;
        set
        {
            _toastMessage = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ToastMessage)));
        }
    }

    public string ToastIconKey
    {
        get => _toastIconKey;
        set
        {
            _toastIconKey = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ToastIconKey)));
        }
    }

    public string ToastBrushKey
    {
        get => _toastBrushKey;
        set
        {
            _toastBrushKey = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ToastBrushKey)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ToastFill)));
        }
    }

    public Brush ToastFill => TryFindResource(ToastBrushKey) as Brush ?? Brushes.Gray;
}
