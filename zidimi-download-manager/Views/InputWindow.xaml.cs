using System.Windows;

namespace Zidimi.DownloadManager.Views;

/// <summary>Small single-field prompt used for rename.</summary>
public partial class InputWindow : Zidimi.UI.Wpf.Controls.Window.ZidimiWindow
{
    public InputWindow(string title, string prompt, string value)
    {
        InitializeComponent();
        Title = title;
        PromptText.Text = prompt;
        ValueBox.Text = value;
        Loaded += (_, _) =>
        {
            ValueBox.Focus();
            var dot = value.LastIndexOf('.');
            ValueBox.Select(0, dot > 0 ? dot : value.Length);
        };
    }

    public string Value => ValueBox.Text.Trim();

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

    private void OnOkClick(object sender, RoutedEventArgs e) => DialogResult = true;
}
