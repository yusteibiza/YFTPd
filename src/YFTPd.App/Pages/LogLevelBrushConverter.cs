using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using YFTPd.Core.Models;

namespace YFTPd.App.Pages;

public sealed class LogLevelBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var key = value is LogLevel level
            ? level switch
            {
                LogLevel.Error => "SystemFillColorCriticalBrush",
                LogLevel.Warning => "SystemFillColorCautionBrush",
                LogLevel.Debug => "TextFillColorTertiaryBrush",
                _ => "TextFillColorSecondaryBrush",
            }
            : "TextFillColorSecondaryBrush";

        if (Application.Current.Resources.TryGetValue(key, out var brush) && brush is Brush resolved)
        {
            return resolved;
        }

        return new SolidColorBrush(Windows.UI.Color.FromArgb(255, 128, 128, 128));
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
