using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Zidimi.DownloadManager.Converters;

/// <summary>Converts a boolean to a GridLength: parameter "trueValue,falseValue".</summary>
public sealed class GridSizeConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var flag = value is true;
        var parts = (parameter as string ?? "0,0").Split(',');
        var trueValue = parts.Length > 0 && double.TryParse(parts[0], NumberStyles.Any, CultureInfo.InvariantCulture, out var t) ? t : 0;
        var falseValue = parts.Length > 1 && double.TryParse(parts[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var f) ? f : 0;
        return new GridLength(flag ? trueValue : falseValue);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
