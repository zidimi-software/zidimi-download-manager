using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Zidimi.DownloadManager.Converters;

/// <summary>Binds an enum property to radio buttons: IsChecked when value == parameter.</summary>
public sealed class EnumEqualsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        Equals(value, parameter);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true && parameter is not null ? parameter : Binding.DoNothing;
}
